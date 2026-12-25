using System.Buffers.Binary;
using System.Net.Sockets;

namespace DeviceOps.Collector.Communication;

public class ModbusTcpClient
{
    private readonly string _host;
    private readonly int _port;
    private readonly int _timeoutMs;

    public ModbusTcpClient(string host, int port, int timeoutMs)
    {
        _host = host;
        _port = port;
        _timeoutMs = timeoutMs;
    }

    public async Task<ushort[]> ReadHoldingRegistersAsync(byte unitId, ushort startAddress, ushort count, CancellationToken cancellationToken)
    {
        using var client = new TcpClient();
        using var timeoutMs = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutMs.CancelAfter(_timeoutMs);
        var token = timeoutMs.Token;

        await client.ConnectAsync(_host, _port, token);
        using var stream = client.GetStream();

        var request = new byte[12];
        BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(0, 2), 1);
        BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(2, 2), 0);
        BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(4, 2), 6);
        request[6] = unitId;
        request[7] = 0x03;
        BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(8, 2), startAddress);
        BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(10, 2), count);
        await stream.WriteAsync(request, token);

        var header = new byte[9];
        await ReadExactlyAsync(stream, header, token);

        var transactionId = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(0, 2));
        var functionCode = header[7];
        if (transactionId != 1)
        {
            throw new ModbusProtocolException($"Unexpected transaction id {transactionId}");
        }
        if ((functionCode & 0x80) != 0)
        {
            throw new ModbusDeviceException((byte)(functionCode & 0x7F), header[8]);
        }
        if (functionCode != 0x03)
        {
            throw new ModbusProtocolException($"Unexpected function code {functionCode}");
        }
        var byteCount = header[8];
        if (byteCount != count * 2)
        {
            throw new ModbusProtocolException($"Unexpected byte count {byteCount}");
        }

        var payload = new byte[byteCount];
        await ReadExactlyAsync(stream, payload, token);
        var register = new ushort[count];
        for (var i = 0; i < count; i++)
        {
            register[i] = BinaryPrimitives.ReadUInt16BigEndian(payload.AsSpan(i * 2, 2));
        }
        return register;
    }
    public async Task WriteSingleRegisterAsync(byte unitId, ushort address, ushort value, CancellationToken cancellationToken)
    {
        using var client = new TcpClient();
        using var timeoutMs = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutMs.CancelAfter(_timeoutMs);
        var token = timeoutMs.Token;

        await client.ConnectAsync(_host, _port, token);
        using var stream = client.GetStream();

        var request = new byte[12];
        BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(0, 2), 1);
        BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(2, 2), 0);
        BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(4, 2), 6);
        request[6] = unitId;
        request[7] = 0x06;
        BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(8, 2), address);
        BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(10, 2), value);
        await stream.WriteAsync(request, token);

        var header = new byte[9];
        await ReadExactlyAsync(stream, header, token);

        var transactionId = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(0, 2));
        var functionCode = header[7];
        if (transactionId != 1)
        {
            throw new ModbusProtocolException($"Unexpected transaction id {transactionId}");
        }
        if ((functionCode & 0x80) != 0)
        {
            throw new ModbusDeviceException((byte)(functionCode & 0x7F), header[8]);
        }
        if (functionCode != 0x06)
        {
            throw new ModbusProtocolException($"Unexpected function code {functionCode}");
        }

        var remaining = new byte[3];
        await ReadExactlyAsync(stream, remaining, token);

        var echoedAddress = (ushort)((header[8] << 8) | remaining[0]);
        var echoedValue = BinaryPrimitives.ReadUInt16BigEndian(remaining.AsSpan(1, 2));
        if (echoedAddress != address)
        {
            throw new ModbusProtocolException($"Unexpected echoed address {echoedAddress}");
        }
        if (echoedValue != value)
        {
            throw new ModbusProtocolException($"Unexpected echoed value {echoedValue}");
        }
    }

    private static async Task ReadExactlyAsync(NetworkStream stream, byte[] buffer, CancellationToken token)
    {
        var offset = 0;
        while (offset < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(offset), token);
            if (read == 0) throw new IOException("Connection closed by Modbus server.");
            offset += read;
        }
    }


}
public class ModbusProtocolException : Exception
{
    public ModbusProtocolException(string message) : base(message) { }
}

public class ModbusDeviceException : Exception
{
    public byte FunctionCode { get; }
    public byte ExceptionCode { get; }
    public ModbusDeviceException(byte functionCode, byte exceptionCode)
        : base($"Modbus exception code {exceptionCode} on function {functionCode}")
    {
        FunctionCode = functionCode;
        ExceptionCode = exceptionCode;
    }
}