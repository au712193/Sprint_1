using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;

using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace SystemMonitor
{
    public class SocketServer
    {
        // Event som MAUI lytter på, når ny data modtages
        public static event Action<string> OnDataReceived;
        public static event Action<string> OnStatusChanged;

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

                    OnStatusChanged?.Invoke("Venter på forbindelse fra WristBand...");

                    // Venter på at C++ klienten forbinder
                    Socket handler = listener.Accept();
                    OnStatusChanged?.Invoke("C++ Klient forbundet!");

                    byte[] buffer = new byte[1024];

                    while (handler.Connected)
                    {
                        int numberOfBytesReceived = handler.Receive(buffer, SocketFlags.None);
                        if (numberOfBytesReceived == 0) break; // Forbindelsen blev lukket

                        string receivedData = Encoding.UTF8.GetString(buffer, 0, numberOfBytesReceived);

                        // Skyd den modtagne streng videre til MAUI
                        OnDataReceived?.Invoke(receivedData.Trim());

                        // Send "ACK" svar retur til C++
                        string reply = "ACK";
                        byte[] replyBytes = Encoding.UTF8.GetBytes(reply);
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