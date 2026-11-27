using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace BO3ControlTool.Services;

public class PS4ConnectionService
{
    public async Task<bool> IsConsoleReachableAsync(string ipAddress)
    {
        try
        {
            using var ping = new Ping();

            var reply = await ping.SendPingAsync(
                ipAddress,
                3000
            );

            return reply.Status == IPStatus.Success;
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> IsPortOpenAsync(
        string ipAddress,
        int port)
    {
        try
        {
            using var client = new TcpClient();

            var connection = client.ConnectAsync(
                ipAddress,
                port
            );

            var timeout = Task.Delay(3000);

            var completed = await Task.WhenAny(
                connection,
                timeout
            );

            if (completed != connection)
                return false;

            await connection;

            return client.Connected;
        }
        catch
        {
            return false;
        }
    }
}
