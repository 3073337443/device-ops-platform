using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace DeviceOps.Collector.Simulation;

public class ModbusStationServer
{
    private readonly long[] _deviceIds;
    private readonly SimulatorOptions _options;
    private readonly int _port;
    private readonly byte? _forcedExceptionCode;

    public ModbusStationServer(long[] deviceIds, SimulatorOptions options, int port, byte? forcedExceptionCode = null)
    {
        _deviceIds = deviceIds;
        _options = options;
        _port = port;
        _forcedExceptionCode = forcedExceptionCode;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var simulator = new StationSimulator(_deviceIds, _options);
        var registers = _deviceIds.Distinct().ToDictionary(id => (byte)id, _ => new ushort[4]);

        var initialFrame = simulator.Tick(DateTime.UtcNow);
        foreach (var sample in initialFrame.Samples)
        {
            if (registers.TryGetValue((byte)sample.DeviceId, out var regs))
            {
                lock (regs) regs[0] = (ushort)Math.Clamp((int)Math.Round(sample.Value * 10), 0, ushort.MaxValue);
            }
        }
        try
        {
            _ = Task.Run(async () =>
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    await Task.Delay(1000, cancellationToken);
                    var frame = simulator.Tick(DateTime.UtcNow);

                    foreach (var sample in frame.Samples)
                    {
                        if (!registers.TryGetValue((byte)sample.DeviceId, out var regs)) continue;
                        lock (regs)
                        {
                            regs[0] = (ushort)Math.Clamp((int)Math.Round(sample.Value * 10), 0, ushort.MaxValue);
                        }
                    }

                    foreach (var evt in frame.Events)
                    {
                        Console.WriteLine($"[{evt.StationId}] {evt.Type} slot={evt.SlotId} battery={evt.BatteryId} soc={evt.Soc}");
                    }
                }
            }, cancellationToken);
        }
        catch (OperationCanceledException)
        {

        }

        var listener = new TcpListener(IPAddress.Any, _port);
        listener.Start();
        Console.WriteLine($"Modbus TCP slave listening on 0.0.0.0:{_port}, units={string.Join(",", _deviceIds)}");
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var client = await listener.AcceptTcpClientAsync(cancellationToken);
                var deviceIdByUnitId = _deviceIds.ToDictionary(
                    id => checked((byte)id),
                    id => id);
                _ = HandleClientAsync(client, registers, simulator, deviceIdByUnitId, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {

        }
        finally
        {
            listener.Stop();
        }
    }
    private async Task HandleClientAsync(TcpClient client, Dictionary<byte, ushort[]> registers, StationSimulator simulator, Dictionary<byte, long> deviceIdByUnitId, CancellationToken ct)
    {
        using (client)
        {
            var stream = client.GetStream();
            var mbap = new byte[8];
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    await ReadExactlyAsync(stream, mbap, ct);

                    var transactionId = BinaryPrimitives.ReadUInt16BigEndian(mbap.AsSpan(0, 2));
                    var protocolId = BinaryPrimitives.ReadUInt16BigEndian(mbap.AsSpan(2, 2));
                    var length = BinaryPrimitives.ReadUInt16BigEndian(mbap.AsSpan(4, 2));
                    var unitId = mbap[6];
                    var functionCode = mbap[7];
                    var pdu = new byte[Math.Max(0, length - 2)];
                    if (pdu.Length > 0) await ReadExactlyAsync(stream, pdu, ct);

                    byte[] response;

                    if (_forcedExceptionCode is not null)
                    {
                        response = BuildException(transactionId, unitId, functionCode, _forcedExceptionCode.Value);
                    }
                    else if (protocolId != 0 || !registers.TryGetValue(unitId, out var regs) || !deviceIdByUnitId.TryGetValue(unitId, out var deviceId))
                    {
                        response = BuildException(transactionId, unitId, functionCode, 0x0B);
                    }
                    else
                    {
                        lock (regs)
                        {
                            response = BuildResponse(transactionId, unitId, functionCode, pdu, regs, simulator, deviceId);
                        }
                    }
                    await stream.WriteAsync(response, ct);

                }
            }
            catch (IOException) { }
            catch (OperationCanceledException) { }
        }
    }

    private byte[] BuildResponse(ushort tid, byte unitId, byte fc, byte[] pdu, ushort[] regs, StationSimulator simulator, long deviceId)
    {
        if (fc == 0x06)
        {
            if (pdu.Length < 4) return BuildException(tid, unitId, fc, 0x03);
            var address = BinaryPrimitives.ReadUInt16BigEndian(pdu.AsSpan(0, 2));
            var value = BinaryPrimitives.ReadUInt16BigEndian(pdu.AsSpan(2, 2));
            if (address != 1) return BuildException(tid, unitId, fc, 0x02);
            if (value == 0 || value > _options.SlotsPerStation) return BuildException(tid, unitId, fc, 0x03);

            if (!simulator.TryOpenSlot(deviceId, (int)value))
            {
                Console.WriteLine($"[{deviceId}] FC06 slot={value} rejected, slots={simulator.DescribeSlots(deviceId)}");
                return BuildException(tid, unitId, fc, 0x04);
            }

            Console.WriteLine($"[{deviceId}] FC06 slot={value} accepted");
            var echo = new byte[12];
            BinaryPrimitives.WriteUInt16BigEndian(echo.AsSpan(0, 2), tid);
            BinaryPrimitives.WriteUInt16BigEndian(echo.AsSpan(2, 2), 0);
            BinaryPrimitives.WriteUInt16BigEndian(echo.AsSpan(4, 2), 6);
            echo[6] = unitId;
            echo[7] = fc;
            BinaryPrimitives.WriteUInt16BigEndian(echo.AsSpan(8, 2), address);
            BinaryPrimitives.WriteUInt16BigEndian(echo.AsSpan(10, 2), value);
            return echo;
        }


        if (fc != 0x03) return BuildException(tid, unitId, fc, 0x01);
        if (pdu.Length < 4) return BuildException(tid, unitId, fc, 0x03);
        var start = BinaryPrimitives.ReadUInt16BigEndian(pdu.AsSpan(0, 2));
        var count = BinaryPrimitives.ReadUInt16BigEndian(pdu.AsSpan(2, 2));
        if (count == 0 || count > 125 || start + count > regs.Length)
        {
            return BuildException(tid, unitId, fc, 0x02);
        }
        var response = new byte[9 + count * 2];
        BinaryPrimitives.WriteUInt16BigEndian(response.AsSpan(0, 2), tid);
        BinaryPrimitives.WriteUInt16BigEndian(response.AsSpan(2, 2), 0);
        BinaryPrimitives.WriteUInt16BigEndian(response.AsSpan(4, 2), (ushort)(3 + count * 2));
        response[6] = unitId;
        response[7] = fc;
        response[8] = (byte)(count * 2);
        for (var i = 0; i < count; i++)
        {
            BinaryPrimitives.WriteUInt16BigEndian(response.AsSpan(9 + i * 2, 2), regs[start + i]);
        }
        return response;
    }

    private static byte[] BuildException(ushort tid, byte unitId, byte fc, byte code)
    {
        var response = new byte[9];
        BinaryPrimitives.WriteUInt16BigEndian(response.AsSpan(0, 2), tid);
        BinaryPrimitives.WriteUInt16BigEndian(response.AsSpan(2, 2), 0);
        BinaryPrimitives.WriteUInt16BigEndian(response.AsSpan(4, 2), 3);
        response[6] = unitId;
        response[7] = (byte)(fc | 0x80);
        response[8] = code;
        return response;
    }

    private static async Task ReadExactlyAsync(NetworkStream stream, byte[] buffer, CancellationToken ct)
    {
        var offset = 0;
        while (offset < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(offset), ct);
            if (read == 0) throw new IOException("Connection closed.");
            offset += read;
        }
    }

}