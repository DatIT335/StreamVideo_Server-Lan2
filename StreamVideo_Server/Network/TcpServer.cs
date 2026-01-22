using StreamVideo_Server.Common;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;

namespace StreamVideo_Server.Network
{
    public class TcpServer
    {
        private List<TcpListener> _listeners = new List<TcpListener>();
        private List<ClientSession> _clients = new List<ClientSession>();
        private X509Certificate2 _serverCert;
        private bool _dangChay = false;

        public event Action<string>? OnLog;

        public TcpServer(int portGoc)
        {
            // Tự động mở 3 cổng: Ví dụ 9000, 9001, 9002
            for (int i = 0; i < 3; i++)
            {
                int port = portGoc + i;
                _listeners.Add(new TcpListener(IPAddress.Any, port));
            }

            string certPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "server.pfx");
            _serverCert = new X509Certificate2(certPath, "123456");
        }

        public async Task BatDauAsync()
        {
            _dangChay = true;
            OnLog?.Invoke($"Server đang khởi động trên các cổng: {string.Join(", ", _listeners.Select(l => ((IPEndPoint)l.LocalEndpoint).Port))}");

            List<Task> tasks = new List<Task>();
            foreach (var listener in _listeners)
            {
                listener.Start();
                tasks.Add(LangNgheTrenCong(listener));
            }

            try
            {
                await Task.WhenAll(tasks);
            }
            catch (Exception ex)
            {
                if (_dangChay) OnLog?.Invoke($"Lỗi tổng Server: {ex.Message}");
            }
        }

        private async Task LangNgheTrenCong(TcpListener listener)
        {
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            OnLog?.Invoke($"-> Đã mở cổng {port}");

            while (_dangChay)
            {
                try
                {
                    TcpClient client = await listener.AcceptTcpClientAsync();
                    OnLog?.Invoke($"Client kết nối vào cổng {port}: {client.Client.RemoteEndPoint}");
                    _ = Task.Run(() => XuLyKhachHang(client));
                }
                catch (Exception ex)
                {
                    if (_dangChay) OnLog?.Invoke($"Lỗi tại cổng {port}: {ex.Message}");
                }
            }
        }

        private async Task XuLyKhachHang(TcpClient client)
        {
            ClientSession session = null;
            try
            {
                SslStream sslStream = new SslStream(client.GetStream(), false);
                await sslStream.AuthenticateAsServerAsync(_serverCert, false, System.Security.Authentication.SslProtocols.Tls13, false);

                session = new ClientSession(client, sslStream);

                // --- SỬA ĐỔI 1: Truyền thêm 'session' vào hàm Broadcast để biết ai đang gửi ---
                session.OnVideoPacketReceived += (videoData) =>
                {
                    BroadcastVideoFrame(videoData, session); // <--- Thêm session vào đây
                };

                session.OnAudioPacketReceived += (audioData) =>
                {
                    BroadcastAudio(audioData, session); // <--- Thêm session vào đây
                };
                // ---------------------------------------------------------------------------

                lock (_clients) { _clients.Add(session); }

                await session.XuLyAsync();
            }
            catch { }
            finally
            {
                if (session != null)
                {
                    lock (_clients) { _clients.Remove(session); }
                }
            }
        }

        public int GetConnectedPort(string ipAddress)
        {
            lock (_clients)
            {
                foreach (var session in _clients)
                {
                    if (session.Client.Connected)
                    {
                        string clientIp = ((IPEndPoint)session.Client.Client.RemoteEndPoint).Address.ToString();
                        if (clientIp == ipAddress)
                        {
                            return ((IPEndPoint)session.Client.Client.LocalEndPoint).Port;
                        }
                    }
                }
            }
            return -1;
        }

        // --- SỬA ĐỔI 2: Hàm Broadcast nhận thêm tham số 'sender' ---
        public void BroadcastVideoFrame(byte[] imageBytes, ClientSession sender)
        {
            byte[] encryptedData = AesHelper.Encrypt(imageBytes);

            lock (_clients)
            {
                foreach (var session in _clients)
                {
                    // QUAN TRỌNG: Nếu là chính người gửi thì KHÔNG gửi lại
                    if (session == sender) continue;

                    if (session.IsLoggedIn && session.Client.Connected)
                        session.GuiDuLieu(2, encryptedData);
                }
            }
        }

        // --- SỬA ĐỔI 3: Tương tự với Audio ---
        public void BroadcastAudio(byte[] audioData, ClientSession sender)
        {
            lock (_clients)
            {
                foreach (var session in _clients)
                {
                    // QUAN TRỌNG: Chặn tiếng vọng (Echo Cancellation thủ công)
                    // Không gửi lại âm thanh cho chính người nói
                    if (session == sender) continue;

                    if (session.IsLoggedIn && session.Client.Connected)
                        session.GuiDuLieu(3, audioData);
                }
            }
        }

        public void Dung()
        {
            _dangChay = false;
            foreach (var l in _listeners)
            {
                try { l.Stop(); } catch { }
            }
            OnLog?.Invoke("Server đã dừng toàn bộ cổng.");
        }
    }
}