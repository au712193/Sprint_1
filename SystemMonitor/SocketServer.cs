using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace SystemMonitor
{
    public class SocketServer
    {
        public void RunServer()
        {
            IPAddress iPAddress = IPAddress.Any;
            IPEndPoint iPEndPoint = new IPEndPoint(iPAddress, 2000);

            using Socket listener = new Socket(iPEndPoint.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
            listener.Bind(iPEndPoint);

            Console.WriteLine($"Listning on: {iPAddress}");
            listener.Listen();

            var handler = listener.Accept();

            while (true)
            {
                byte[] buffer = new byte[1024];
                int numberOfBytesReceived = handler.Receive(buffer, SocketFlags.None);
                string receivedData = Encoding.UTF8.GetString(buffer, 0, numberOfBytesReceived);
                Console.WriteLine($"Server received:{receivedData}");

                string reply = "ACK";
                byte[] replyBytes = Encoding.UTF8.GetBytes(reply);
                handler.Send(replyBytes, SocketFlags.None);
            }
        }
    }
}
