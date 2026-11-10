using SystemMonitor;

namespace DataAccess
{
    public class Program
    {
        static void Main(string[] args)
        {
            SocketServer server = new SocketServer();
            server.RunServer();
        }
    }
}
