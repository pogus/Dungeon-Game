using System.Net;
using System.Net.Sockets;

/// <summary>Local development startup decisions; never takes over a valid lobby.</summary>
public static class DirectSceneStartupPolicy
{
    public static bool UseLocalSession(bool validLobby, bool editor, bool explicitDevelopment)
        => !validLobby && (editor || explicitDevelopment);

    public static ushort AvailablePort(ushort preferred)
    {
        for(int port=preferred;port<=System.Math.Min(65535,preferred+20);port++)
        {
            try
            {
                using(var socket=new Socket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp))
                {
                    socket.ExclusiveAddressUse=true;
                    socket.Bind(new IPEndPoint(IPAddress.Any,port));
                }
                return (ushort)port;
            }
            catch(SocketException){}
        }
        throw new SocketException((int)SocketError.AddressAlreadyInUse);
    }
}
