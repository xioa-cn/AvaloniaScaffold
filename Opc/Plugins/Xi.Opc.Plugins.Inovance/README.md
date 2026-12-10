# 汇川 Modbus TCP 驱动

驱动通过 `IDeviceDriver` 提供读取和可选写入，仅使用 .NET 基础类库；`XiOpcUaServer` 在自己的模块容器中注册该驱动。此注册不会启动监听端口或连接 PLC。

| 连接项 | 默认值 | 说明 |
| --- | --- | --- |
| `Host` | 必填 | PLC 主机名或 IP |
| `Port` | `502` | PLC 的 Modbus TCP 服务端口 |
| `Station` | `1` | Modbus 单元标识，范围 1–247 |
| `TimeoutMs` | `1500` | 连接或单次请求的超时，范围 100–30000 毫秒 |
| `WordOrder` | `HighFirst` | 32 位点位的寄存器字序，可设为 `LowFirst` |
| `EnableWrites` | `false` | 显式设为 `true` 后允许点位写入 |

地址格式为 `区域:零基偏移`。布尔点位使用 `Coil` 或 `DiscreteInput`，如 `Coil:0`；`Int16`、`Int32`、`Float` 使用 `HoldingRegister` 或 `InputRegister`，如 `HoldingRegister:100`。32 位点位占两个连续寄存器。请根据具体 PLC 系列和项目点表确认地址，不会自动转换 `D100`、`MW100` 或 `40001` 一类表示。

调用 `ReadBatch(points)` 批量读取。相同区域内连续或重叠的地址合为一帧，跨区域、地址有空洞或超过单帧上限时分帧；32 位点位不拆分。返回值与传入点位顺序一致。`Base` 按连接实例串行收发，同一连接一次只收发一帧，不同连接可以并行。多帧批次不是原子快照，传入的点位列表在读取期间不得修改。

其他 Modbus TCP 插件可以直接复用 `Base` 的 `ModbusTcpConnection.Connect`。其他协议可以继承 `SerializedDeviceConnection`，实现 `ReadCore` 和 `DisposeCore`；默认批读依次读取，协议若支持批读，可覆盖 `ReadBatch` 并通过 `ExecuteSerialized` 保护每次收发。

调用 `Write(point, value)` 写入单个点位。仅支持 `Coil` 的 `bool` 和 `HoldingRegister` 的 `short`、`int`、`float`，值的实际类型须与点位类型一致。32 位值的两个寄存器在同一请求中写入。写入与读取共用连接锁并校验写入回执。写入超时不代表设备一定没有执行，驱动不会自动重试。

收到 PLC 返回的 Modbus 异常时，连接保留；网络中断、超时或报文校验失败时连接关闭，调用方须重新调用 `Connect`。当前模块尚未启动 OPC UA 服务端。
