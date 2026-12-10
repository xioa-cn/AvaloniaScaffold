namespace Xi.Opc.Plugins.Base;

public abstract class SerializedDeviceConnection : IDeviceConnection {
    private readonly object _gate = new();
    private bool _disposed;

    public object Read(DevicePoint point) {
        ArgumentNullException.ThrowIfNull(point);
        return ExecuteSerialized(() => ReadCore(point));
    }

    public virtual IReadOnlyList<object> ReadBatch(IReadOnlyList<DevicePoint> points) {
        ArgumentNullException.ThrowIfNull(points);
        if (points.Count == 0) return ExecuteSerialized(Array.Empty<object>);
        var values = new object[points.Count];
        for (var index = 0; index < values.Length; index++) {
            values[index] = Read(points[index]);
        }
        return values;
    }

    protected abstract object ReadCore(DevicePoint point);
    protected virtual void WriteCore(DevicePoint point, object value) => throw new NotSupportedException("此连接不支持写入。");
    protected abstract void DisposeCore();

    public void Write(DevicePoint point, object value) {
        ArgumentNullException.ThrowIfNull(point);
        ArgumentNullException.ThrowIfNull(value);
        ExecuteSerialized(() => {
            WriteCore(point, value);
            return true;
        });
    }

    protected TResult ExecuteSerialized<TResult>(Func<TResult> operation) {
        lock (_gate) {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return operation();
        }
    }

    public void Dispose() {
        lock (_gate) {
            if (_disposed) return;
            _disposed = true;
            DisposeCore();
        }
        GC.SuppressFinalize(this);
    }
}
