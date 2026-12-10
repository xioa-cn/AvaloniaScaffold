using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using Xi.Opc.Plugins.Base;
using Xi.Opc.Plugins.Inovance;

using var listener = new TcpListener(IPAddress.Loopback, 0);
listener.Start();
var port = ((IPEndPoint)listener.LocalEndpoint).Port.ToString();
var driver = new Inovance();

IDeviceConnection Connect(string order = "HighFirst", bool write = false, int timeout = 500) => driver.Connect(new Dictionary<string, string> {
    ["Host"] = "127.0.0.1", ["Port"] = port, ["Station"] = "7", ["WordOrder"] = order,
    ["TimeoutMs"] = timeout.ToString(), ["EnableWrites"] = write ? "true" : "false"
});

static void Check(bool condition) {
    if (!condition) throw new Exception("Modbus assertion failed.");
}

static void Throws<TException>(Action action) where TException : Exception {
    try { action(); } catch (TException) { return; }
    throw new Exception($"Expected {typeof(TException).Name}.");
}

async Task Respond(NetworkStream stream, byte function, ushort offset, ushort count, byte[] pdu,
    bool badTransaction = false) {
    var header = new byte[12];
    await stream.ReadExactlyAsync(header);
    Check(header[2] == 0 && header[3] == 0 && header[4] == 0 && header[5] == 6 && header[6] == 7 && header[7] == function);
    Check(BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(8)) == offset);
    Check(BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(10)) == count);
    if (badTransaction) header[1] ^= 0xFF;
    await stream.WriteAsync(header.AsMemory(0, 3));
    await Task.Delay(15);
    await stream.WriteAsync(new byte[] { 0, 0, (byte)(pdu.Length + 1), 7 });
    if (!badTransaction) await stream.WriteAsync(pdu);
}

async Task ExpectWrite(NetworkStream stream, byte[] pdu, bool badEcho = false) {
    var request = new byte[7 + pdu.Length];
    await stream.ReadExactlyAsync(request);
    Check(request[5] == pdu.Length + 1 && request[6] == 7 && request.AsSpan(7).SequenceEqual(pdu));
    request[5] = 6;
    if (badEcho) request[9] ^= 1;
    await stream.WriteAsync(request.AsMemory(0, 12));
}

var slowRequested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
var releaseSlow = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
var simulator = Task.Run(async () => {
    using (var client = await listener.AcceptTcpClientAsync()) {
        var stream = client.GetStream();
        await Respond(stream, 1, 16, 1, [1, 1, 1]);
        await Respond(stream, 2, 0, 1, [2, 1, 0]);
        await Respond(stream, 3, 50, 1, [0x83, 2]);
        await Respond(stream, 3, 50, 1, [3, 2, 0xff, 0xfe]);
        await Respond(stream, 4, 100, 2, [4, 4, 0xff, 0xfe, 0x12, 0x34]);
        await Respond(stream, 3, 100, 2, [3, 4, 0x3f, 0xc0, 0, 0]);
        await Respond(stream, 3, 1, 1, [3, 2, 0, 0], badTransaction: true);
    }
    using (var client = await listener.AcceptTcpClientAsync()) {
        var stream = client.GetStream();
        await Respond(stream, 4, 200, 2, [4, 4, 0, 0, 0x3f, 0xc0]);
        await stream.ReadExactlyAsync(new byte[12]);
        await Task.Delay(700);
    }
    using (var client = await listener.AcceptTcpClientAsync()) {
        var stream = client.GetStream();
        await Respond(stream, 1, 0, 9, [1, 2, 0x81, 0x01]);
        var registers = new byte[250];
        for (var index = 0; index < 124; index++) {
            BinaryPrimitives.WriteUInt16BigEndian(registers.AsSpan(index * 2), (ushort)index);
        }
        await Respond(stream, 3, 0, 124, [3, 248, .. registers.AsSpan(0, 248)]);
        await Respond(stream, 3, 124, 2, [3, 4, 0x3F, 0xC0, 0, 0]);
        await Respond(stream, 3, 128, 1, [3, 2, 0, 128]);
    }
    using (var client = await listener.AcceptTcpClientAsync()) {
        var stream = client.GetStream();
        var transactions = new HashSet<ushort>();
        for (ushort index = 0; index < 12; index++) {
            var request = new byte[12];
            await stream.ReadExactlyAsync(request);
            Check(transactions.Add(BinaryPrimitives.ReadUInt16BigEndian(request)));
            var offset = BinaryPrimitives.ReadUInt16BigEndian(request.AsSpan(8));
            var count = BinaryPrimitives.ReadUInt16BigEndian(request.AsSpan(10));
            var mode = (offset / 2) % 3;
            await Task.Delay(10);
            Check(!stream.DataAvailable);
            if (mode == 2) {
                Check(request[7] == 6 && count == offset + 100);
                await stream.WriteAsync(request);
                continue;
            }
            Check(request[7] == 3 && count == mode + 1);
            BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(4), (ushort)(3 + count * 2));
            byte[] response = [.. request.AsSpan(0, 8), (byte)(count * 2), 0, (byte)offset];
            if (count == 2) response = [.. response, 0, (byte)(offset + 1)];
            await stream.WriteAsync(response);
        }
    }
    using (var client = await listener.AcceptTcpClientAsync()) {
        var stream = client.GetStream();
        await ExpectWrite(stream, [5, 0, 1, 0xFF, 0]);
        await ExpectWrite(stream, [6, 0, 2, 0xFF, 0xFE]);
        await ExpectWrite(stream, [16, 0, 3, 0, 2, 4, 0x12, 0x34, 0xFF, 0xFE]);
        await ExpectWrite(stream, [16, 0, 5, 0, 2, 4, 0, 0, 0x3F, 0xC0]);
        await ExpectWrite(stream, [6, 0, 2, 0xFF, 0xFE], badEcho: true);
    }
    using var slow = await listener.AcceptTcpClientAsync();
    using var fast = await listener.AcceptTcpClientAsync();
    var slowRequest = new byte[12];
    await slow.GetStream().ReadExactlyAsync(slowRequest);
    slowRequested.SetResult();
    await Respond(fast.GetStream(), 3, 10, 1, [3, 2, 0, 10]);
    await releaseSlow.Task;
    await slow.GetStream().WriteAsync(new byte[] { slowRequest[0], slowRequest[1], 0, 0, 0, 5, 7, 3, 2, 0, 9 });
});

using (var connection = Connect()) {
    Throws<InvalidOperationException>(() => connection.Write(new("Coil", "Coil:16", PointType.Boolean), true));
    Check(connection.Read(new("Coil", "Coil:16", PointType.Boolean)) is true);
    Check(connection.Read(new("Input", "DiscreteInput:0", PointType.Boolean)) is false);
    var point = new DevicePoint("Signed", "HoldingRegister:50", PointType.Int16);
    Throws<IOException>(() => connection.Read(point));
    Check(connection.Read(point) is short signed && signed == -2);
    Check(connection.Read(new("Int", "InputRegister:100", PointType.Int32)) is int number && number == unchecked((int)0xfffe1234));
    Check(connection.Read(new("Float", "HoldingRegister:100", PointType.Float)) is 1.5f);
    Throws<ArgumentException>(() => connection.Read(new("Invalid", "InputRegister:65535", PointType.Int32)));
    var invalidFrame = new DevicePoint("Frame", "HoldingRegister:1", PointType.Int16);
    Throws<IOException>(() => connection.Read(invalidFrame));
    Throws<ObjectDisposedException>(() => connection.Read(invalidFrame));
}
using (var connection = Connect("LowFirst")) {
    Check(connection.Read(new("Float", "InputRegister:200", PointType.Float)) is 1.5f);
    var point = new DevicePoint("Timeout", "HoldingRegister:1", PointType.Int16);
    Throws<TimeoutException>(() => connection.Read(point));
    Throws<ObjectDisposedException>(() => connection.Read(point));
}
using (var connection = Connect()) {
    var points = Enumerable.Range(0, 124).Select(index => new DevicePoint($"Register{index}",
        $"HoldingRegister:{index}", PointType.Int16)).Reverse().ToList();
    points.Insert(0, new("Float", "HoldingRegister:124", PointType.Float));
    points.Add(new("Gap", "HoldingRegister:128", PointType.Int16));
    points.AddRange(Enumerable.Range(0, 9).Select(index => new DevicePoint($"Coil{index}", $"Coil:{index}", PointType.Boolean)));
    var values = connection.ReadBatch(points);
    Check(values.Count == points.Count && values[0] is 1.5f);
    for (var index = 0; index < 124; index++) Check(values[index + 1] is short value && value == 123 - index);
    Check(values[125] is short separated && separated == 128);
    for (var index = 0; index < 9; index++) Check(values[126 + index] is bool bit && bit == (index is 0 or 7 or 8));
}
using (var connection = Connect(write: true)) {
    using var start = new ManualResetEventSlim();
    var readers = Enumerable.Range(0, 12).Select(index => Task.Factory.StartNew(() => {
        start.Wait();
        var offset = index * 2;
        var point = new DevicePoint($"Register{offset}", $"HoldingRegister:{offset}", PointType.Int16);
        if (index % 3 == 0) {
            Check(connection.Read(point) is short single && single == offset);
        } else if (index % 3 == 1) {
            var values = connection.ReadBatch([new("Next", $"HoldingRegister:{offset + 1}", PointType.Int16), point]);
            Check(values[0] is short next && next == offset + 1 && values[1] is short current && current == offset);
        } else {
            connection.Write(point, (short)(offset + 100));
        }
    }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();
    start.Set();
    await Task.WhenAll(readers);
}
using (var connection = Connect("LowFirst", write: true)) {
    Throws<NotSupportedException>(() => connection.Write(new("Input", "InputRegister:0", PointType.Int16), (short)1));
    var word = new DevicePoint("Word", "HoldingRegister:2", PointType.Int16);
    Throws<ArgumentException>(() => connection.Write(word, 1));
    connection.Write(new("Coil", "Coil:1", PointType.Boolean), true);
    connection.Write(word, (short)-2);
    connection.Write(new("Int", "HoldingRegister:3", PointType.Int32), unchecked((int)0xFFFE1234));
    connection.Write(new("Float", "HoldingRegister:5", PointType.Float), 1.5f);
    Throws<IOException>(() => connection.Write(word, (short)-2));
    Throws<ObjectDisposedException>(() => connection.Write(word, (short)-2));
}
using (var slow = Connect(timeout: 3000))
using (var fast = Connect(timeout: 1000)) {
    var slowRead = Task.Run(() => slow.Read(new("Slow", "HoldingRegister:9", PointType.Int16)));
    await slowRequested.Task.WaitAsync(TimeSpan.FromSeconds(2));
    try {
        Check(fast.Read(new("Fast", "HoldingRegister:10", PointType.Int16)) is short fastValue && fastValue == 10);
        Check(!slowRead.IsCompleted);
    } finally {
        releaseSlow.TrySetResult();
    }
    Check(await slowRead is short slowValue && slowValue == 9);
}
await simulator;
Console.WriteLine("Native Modbus loopback checks passed.");
