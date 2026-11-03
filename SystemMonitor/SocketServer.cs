using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace SystemMonitor
{
    public class SocketServer
    {
        // Instans-events
        public event Action<string> OnDataReceived;
        public event Action<string> OnStatusChanged;

        public void RunServer()
        {
            Task.Run(() =>
            {
                try
                {
                    IPAddress ipAddress = IPAddress.Any;
                    IPEndPoint ipEndPoint = new IPEndPoint(ipAddress, 2000);

                    using Socket listener = new Socket(ipEndPoint.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
                    listener.Bind(ipEndPoint);
                    listener.Listen(5);

                    OnStatusChanged?.Invoke("Venter på forbindelse...");

                    Socket handler = listener.Accept();
                    OnStatusChanged?.Invoke("Klient forbundet!");

                    byte[] buffer = new byte[1024];

                    while (handler.Connected)
                    {
                        int bytesRead = handler.Receive(buffer, SocketFlags.None);
                        if (bytesRead == 0) break;

                        string receivedData = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                        OnDataReceived?.Invoke(receivedData.Trim());

                        // Send ACK retur
                        byte[] replyBytes = Encoding.UTF8.GetBytes("ACK");
                        handler.Send(replyBytes, SocketFlags.None);
                    }

                    OnStatusChanged?.Invoke("Klient afbrød forbindelsen.");
                }
                catch (Exception ex)
                {
                    OnStatusChanged?.Invoke($"Fejl: {ex.Message}");
                }
            });
        }
    }
}