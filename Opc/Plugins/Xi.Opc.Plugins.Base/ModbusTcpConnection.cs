using System.Buffers.Binary;
using System.Globalization;
using System.Net.Sockets;

namespace Xi.Opc.Plugins.Base;

public static class ModbusTcpConnection {
    public static IDeviceConnection Connect(IReadOnlyDictionary<string, string> settings) {
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.TryGetValue("Host", out var host) || string.IsNullOrWhiteSpace(host)) {
            throw new ArgumentException("Modbus TCP 连接需要配置 Host。", nameof(settings));
        }

        var port = ReadNumber(settings, "Port", 502, 1, 65535);
        var station = (byte)ReadNumber(settings, "Station", 1, 1, 247);
        var timeout = ReadNumber(settings, "TimeoutMs", 1500, 100, 30000);
        if (!bool.TryParse(settings.GetValueOrDefault("EnableWrites", "false"), out var enableWrites)) {
            throw new ArgumentException("EnableWrites 必须是布尔值。", nameof(settings));
        }
        var wordOrder = settings.GetValueOrDefault("WordOrder", "HighFirst");
        var highFirst = wordOrder switch {
            "HighFirst" => true,
            "LowFirst" => false,
            _ => throw new ArgumentException("WordOrder 必须是 HighFirst 或 LowFirst。", nameof(settings))
        };

        var client = new TcpClient { NoDelay = true };
        try {
            using var cancellation = new CancellationTokenSource(timeout);
            client.ConnectAsync(host, port, cancellation.Token).AsTask().GetAwaiter().GetResult();
            return new Connection(client, station, highFirst, timeout, enableWrites);
        } catch (OperationCanceledException exception) {
            client.Dispose();
            throw new TimeoutException("建立 Modbus TCP 连接超时。", exception);
        } catch {
            client.Dispose();
            throw;
        }
    }

    private static int ReadNumber(IReadOnlyDictionary<string, string> settings, string key, int fallback,
        int minimum, int maximum) {
        if (!settings.TryGetValue(key, out var text)) return fallback;
        if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) &&
            value >= minimum && value <= maximum) return value;
        throw new ArgumentException($"{key} 必须是 {minimum} 到 {maximum} 之间的整数。", nameof(settings));
    }

    private sealed class Connection(TcpClient client, byte station, bool highFirst, int timeout, bool enableWrites)
        : SerializedDeviceConnection {
        private readonly NetworkStream _stream = client.GetStream();
        private ushort _transactionId;

        protected override object ReadCore(DevicePoint point) {
            var address = ParsePoint(point, 0);
            var response = ReadFrame(address.Function, address.Offset, address.Quantity);
            return Decode(address, address.Offset, response);
        }

        protected override void WriteCore(DevicePoint point, object value) {
            if (!enableWrites) throw new InvalidOperationException("Modbus TCP 写入未启用。");
            var address = ParsePoint(point, 0);
            if (address.Function is not (1 or 3)) throw new NotSupportedException("只允许写入线圈和保持寄存器。");

            var function = address.Function == 1 ? (byte)5 : address.Quantity == 1 ? (byte)6 : (byte)16;
            var data = new byte[function == 16 ? 9 : 4];
            BinaryPrimitives.WriteUInt16BigEndian(data, address.Offset);
            switch (address.Type, value) {
                case (PointType.Boolean, bool bit):
                    BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(2), bit ? (ushort)0xFF00 : (ushort)0);
                    break;
                case (PointType.Int16, short number):
                    BinaryPrimitives.WriteInt16BigEndian(data.AsSpan(2), number);
                    break;
                case (PointType.Int32, int number):
                    EncodeDoubleRegister(data, number);
                    break;
                case (PointType.Float, float number):
                    EncodeDoubleRegister(data, BitConverter.SingleToInt32Bits(number));
                    break;
                default:
                    throw new ArgumentException($"写入值必须与点位类型 {point.Type} 匹配。", nameof(value));
            }
            Exchange(function, data, 5, isWrite: true);
        }

        private void EncodeDoubleRegister(byte[] data, int bits) {
            BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(2), 2);
            data[4] = 4;
            BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(highFirst ? 5 : 7), (ushort)(bits >>> 16));
            BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(highFirst ? 7 : 5), unchecked((ushort)bits));
        }

        public override IReadOnlyList<object> ReadBatch(IReadOnlyList<DevicePoint> points) {
            ArgumentNullException.ThrowIfNull(points);
            var addresses = new PointAddress[points.Count];
            for (var index = 0; index < addresses.Length; index++) {
                addresses[index] = ParsePoint(points[index], index);
            }
            Array.Sort(addresses, (left, right) => left.Function != right.Function
                ? left.Function.CompareTo(right.Function)
                : left.Offset.CompareTo(right.Offset));

            var values = new object[addresses.Length];
            if (addresses.Length == 0) return ExecuteSerialized(() => values);
            for (var start = 0; start < addresses.Length;) {
                var first = addresses[start];
                var limit = IsBitFunction(first.Function) ? 2000 : 125;
                var endOffset = first.Offset + first.Quantity;
                var next = start + 1;
                while (next < addresses.Length) {
                    var candidate = addresses[next];
                    if (candidate.Function != first.Function || candidate.Offset > endOffset ||
                        candidate.Offset + candidate.Quantity - first.Offset > limit) break;
                    endOffset = Math.Max(endOffset, candidate.Offset + candidate.Quantity);
                    next++;
                }

                var response = ExecuteSerialized(() =>
                    ReadFrame(first.Function, first.Offset, (ushort)(endOffset - first.Offset)));
                for (var index = start; index < next; index++) {
                    var address = addresses[index];
                    values[address.Index] = Decode(address, first.Offset, response);
                }
                start = next;
            }
            return values;
        }

        private static PointAddress ParsePoint(DevicePoint point, int index) {
            ArgumentNullException.ThrowIfNull(point);
            var text = point.Address;
            if (text is null) throw InvalidAddress(point);
            var separator = text.IndexOf(':');
            if (separator < 1 || !ushort.TryParse(text.AsSpan(separator + 1), NumberStyles.None,
                    CultureInfo.InvariantCulture, out var offset)) throw InvalidAddress(point);

            var area = text[..separator];
            if (point.Type == PointType.Boolean) {
                byte function = area switch {
                    "Coil" => 1,
                    "DiscreteInput" => 2,
                    _ => throw InvalidAddress(point)
                };
                return new PointAddress(index, function, offset, 1, point.Type);
            }

            ushort count = point.Type switch {
                PointType.Int16 => 1,
                PointType.Int32 or PointType.Float when offset < ushort.MaxValue => 2,
                _ => throw InvalidAddress(point)
            };
            byte registerFunction = area switch {
                "HoldingRegister" => 3,
                "InputRegister" => 4,
                _ => throw InvalidAddress(point)
            };
            return new PointAddress(index, registerFunction, offset, count, point.Type);
        }

        private object Decode(PointAddress address, ushort start, byte[] response) {
            var relative = address.Offset - start;
            if (IsBitFunction(address.Function)) return (response[2 + relative / 8] & (1 << (relative % 8))) != 0;
            var bytes = response.AsSpan(2 + relative * 2);
            var first = BinaryPrimitives.ReadUInt16BigEndian(bytes);
            if (address.Type == PointType.Int16) return unchecked((short)first);
            var second = BinaryPrimitives.ReadUInt16BigEndian(bytes[2..]);
            var bits = highFirst ? (first << 16) | second : (second << 16) | first;
            return address.Type == PointType.Float ? (object)BitConverter.Int32BitsToSingle(bits) : bits;
        }

        private static bool IsBitFunction(byte function) => function is 1 or 2;

        private byte[] ReadFrame(byte function, ushort offset, ushort quantity) {
            var expectedBytes = IsBitFunction(function) ? (quantity + 7) / 8 : quantity * 2;
            Span<byte> data = stackalloc byte[4];
            BinaryPrimitives.WriteUInt16BigEndian(data, offset);
            BinaryPrimitives.WriteUInt16BigEndian(data[2..], quantity);
            return Exchange(function, data, expectedBytes + 2, isWrite: false);
        }

        private byte[] Exchange(byte function, ReadOnlySpan<byte> data, int expectedPduLength, bool isWrite) {
            var transactionId = _transactionId = unchecked((ushort)(_transactionId + 1));
            var request = new byte[8 + data.Length];
            BinaryPrimitives.WriteUInt16BigEndian(request, transactionId);
            BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(4), (ushort)(data.Length + 2));
            request[6] = station;
            request[7] = function;
            data.CopyTo(request.AsSpan(8));

            using var cancellation = new CancellationTokenSource(timeout);
            var header = new byte[7];
            try {
                _stream.WriteAsync(request.AsMemory(), cancellation.Token).AsTask().GetAwaiter().GetResult();
                _stream.ReadExactlyAsync(header.AsMemory(), cancellation.Token).AsTask().GetAwaiter().GetResult();
                var length = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(4));
                if (BinaryPrimitives.ReadUInt16BigEndian(header) != transactionId ||
                    BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(2)) != 0 || header[6] != station ||
                    (length != 3 && length != expectedPduLength + 1)) {
                    throw new IOException("Modbus TCP 响应头无效。");
                }
                var response = new byte[length - 1];
                _stream.ReadExactlyAsync(response.AsMemory(), cancellation.Token).AsTask().GetAwaiter().GetResult();
                if (response[0] == (function | 0x80) && response.Length == 2) {
                    throw new ModbusDeviceException(response[1]);
                }
                if (response[0] != function || response.Length != expectedPduLength ||
                    (isWrite ? !response.AsSpan(1).SequenceEqual(data[..4]) : response[1] != expectedPduLength - 2)) {
                    throw new IOException("Modbus TCP 响应内容与请求不匹配。");
                }
                return response;
            } catch (ModbusDeviceException) {
                throw;
            } catch (OperationCanceledException exception) {
                Dispose();
                throw new TimeoutException("Modbus TCP 请求超时。", exception);
            } catch (IOException) {
                Dispose();
                throw;
            }
        }

        private static ArgumentException InvalidAddress(DevicePoint point) => new(
            $"点位 {point.Name} 的地址 {point.Address} 与类型 {point.Type} 不匹配；请使用 Modbus 区域:零基偏移。",
            nameof(point));

        protected override void DisposeCore() => client.Dispose();

        private readonly record struct PointAddress(int Index, byte Function, ushort Offset, ushort Quantity, PointType Type);
    }

    private sealed class ModbusDeviceException(byte code) : IOException($"设备返回 Modbus 异常码 0x{code:X2}。");
}
