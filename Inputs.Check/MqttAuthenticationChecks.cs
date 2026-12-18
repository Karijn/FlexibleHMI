using System.Net;
using System.Net.Sockets;
using System.Text;
using CommunicationManager;

internal static class MqttAuthenticationChecks
{
    public static void Run() => Task.Run(CheckAuthenticationAsync).GetAwaiter().GetResult();

    private static async Task CheckAuthenticationAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            var accepted = listener.AcceptTcpClientAsync(timeout.Token);
            await using var client = new MqttRuntimeClient();
            var connecting = client.ConnectAsync(new MqttConnectionOptions("127.0.0.1", port, "test-client", "test-user", "test-password"), timeout.Token);
            using var broker = await accepted;
            var stream = broker.GetStream();
            var firstByte = new byte[1];
            await stream.ReadExactlyAsync(firstByte, timeout.Token);
            Check(firstByte[0] == 0x10, "first MQTT packet is CONNECT");
            var length = 0;
            var multiplier = 1;
            for (var index = 0; index < 4; index++)
            {
                await stream.ReadExactlyAsync(firstByte, timeout.Token);
                length += (firstByte[0] & 127) * multiplier;
                if ((firstByte[0] & 128) == 0) break;
                multiplier *= 128;
            }
            var packet = new byte[length];
            await stream.ReadExactlyAsync(packet, timeout.Token);
            var offset = 0;
            Check(ReadText(packet, ref offset) == "MQTT", "CONNECT identifies the MQTT protocol");
            Check(packet[offset++] == 4, "CONNECT uses MQTT 3.1.1");
            var flags = packet[offset++];
            Check((flags & 0xC0) == 0xC0 && (flags & 0x04) == 0, "CONNECT includes username and password without a will");
            offset += 2;
            Check(ReadText(packet, ref offset) == "test-client", "CONNECT includes client id");
            Check(ReadText(packet, ref offset) == "test-user", "CONNECT includes username");
            Check(ReadText(packet, ref offset) == "test-password" && offset == packet.Length, "CONNECT includes password");
            await stream.WriteAsync(new byte[] { 0x20, 0x02, 0x00, 0x00 }, timeout.Token);
            await connecting;
            Check(client.IsConnected, "broker acceptance completes authenticated connection");
        }
        finally { listener.Stop(); }
    }

    private static string ReadText(byte[] packet, ref int offset)
    {
        var length = (packet[offset] << 8) | packet[offset + 1];
        offset += 2;
        var result = Encoding.UTF8.GetString(packet, offset, length);
        offset += length;
        return result;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
