using StreamVideo_Server.Common;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;

namespace StreamVideo_Server.Network
{
    public class TcpServer
    {
        private TcpListener _listener;
        private X509Certificate2 _serverCert;
        private bool _dangChay = false;
        private List<ClientSession> _clients = new List<ClientSession>(); // Dùng List để dễ quản lý

        public event Action<string>? OnLog;

        public TcpServer(int port)
        {
            _listener = new TcpListener(IPAddress.Any, port);
            string certPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "server.pfx");
            _serverCert = new X509Certificate2(certPath, "123456");
        }

        public async Task BatDauAsync()
        {
            _listener.Start();
            _dangChay = true;
            OnLog?.Invoke("Server bắt đầu lắng nghe...");

            try
            {
                while (_dangChay)
                {
                    TcpClient client = await _listener.AcceptTcpClientAsync();
                    OnLog?.Invoke($"Client kết nối: {client.Client.RemoteEndPoint}");
                    _ = Task.Run(() => XuLyKhachHang(client));
                }
            }
            catch { }
        }

        private async Task XuLyKhachHang(TcpClient client)
        {
            ClientSession session = null;
            try
            {
                SslStream sslStream = new SslStream(client.GetStream(), false);
                await sslStream.AuthenticateAsServerAsync(_serverCert, false, System.Security.Authentication.SslProtocols.Tls13, false);

                session = new ClientSession(client, sslStream);

                // --- ĐĂNG KÝ SỰ KIỆN TỪ CLIENT ---
                session.OnVideoPacketReceived += (data) => BroadcastVideoFrame(data, session);
                session.OnAudioPacketReceived += (data) => BroadcastAudio(data, session);
                // ---------------------------------

                lock (_clients) { _clients.Add(session); }

                await session.XuLyAsync();
            }
            catch { }
            finally
            {
                if (session != null) lock (_clients) { _clients.Remove(session); }
            }
        }

        // Broadcast Video (Mã hóa ở đây là DUY NHẤT)
        public void BroadcastVideoFrame(byte[] rawData, ClientSession sender)
        {
            // Mã hóa 1 lần duy nhất tại đây
            byte[] encryptedData = AesHelper.Encrypt(rawData);

            lock (_clients)
            {
                foreach (var session in _clients)
                {
                    // Chặn gửi ngược lại cho chính người gửi
                    if (session == sender) continue;

                    if (session.IsLoggedIn && session.Client.Connected)
                        session.GuiDuLieu(2, encryptedData);
                }
            }
        }

        public void BroadcastAudio(byte[] audioData, ClientSession sender)
        {
            lock (_clients)
            {
                foreach (var session in _clients)
                {
                    if (session == sender) continue;

                    if (session.IsLoggedIn && session.Client.Connected)
                        session.GuiDuLieu(3, audioData);
                }
            }
        }

        public void Dung()
        {
            _dangChay = false;
            try { _listener.Stop(); } catch { }
        }
    }
}