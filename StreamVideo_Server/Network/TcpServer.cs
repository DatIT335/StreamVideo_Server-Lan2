using StreamVideo_Server.Common;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;

namespace StreamVideo_Server.Network
{
    public class TcpServer
    {
        // THAY ĐỔI 1: Dùng danh sách Listener thay vì 1 cái
        private List<TcpListener> _listeners = new List<TcpListener>();

        // Dùng List + Lock thay vì ConcurrentBag để dễ xóa client khi ngắt kết nối
        private List<ClientSession> _clients = new List<ClientSession>();

        private X509Certificate2 _serverCert;
        private bool _dangChay = false;

        public event Action<string>? OnLog;

        // THAY ĐỔI 2: Constructor tự mở rộng thêm 2 cổng
        public TcpServer(int portGoc)
        {
            // Tự động mở 3 cổng: Ví dụ 9000, 9001, 9002
            for (int i = 0; i < 3; i++)
            {
                int port = portGoc + i;
                _listeners.Add(new TcpListener(IPAddress.Any, port));
            }

            // Load chứng chỉ (Giữ nguyên logic cũ)
            string certPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "server.pfx");
            _serverCert = new X509Certificate2(certPath, "123456");
        }

        // THAY ĐỔI 3: Chạy song song 3 luồng lắng nghe
        public async Task BatDauAsync()
        {
            _dangChay = true;
            OnLog?.Invoke($"Server đang khởi động trên các cổng: {string.Join(", ", _listeners.Select(l => ((IPEndPoint)l.LocalEndpoint).Port))}");

            List<Task> tasks = new List<Task>();

            foreach (var listener in _listeners)
            {
                listener.Start();
                // Tạo một luồng riêng cho mỗi cổng để không ai chặn ai
                tasks.Add(LangNgheTrenCong(listener));
            }

            try
            {
                // Giữ server chạy mãi mãi cho đến khi tất cả các cổng dừng lại
                await Task.WhenAll(tasks);
            }
            catch (Exception ex)
            {
                if (_dangChay) OnLog?.Invoke($"Lỗi tổng Server: {ex.Message}");
            }
        }

        // --- HÀM RIÊNG ĐỂ XỬ LÝ TỪNG CỔNG ---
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

                    // Xử lý logic khách hàng ở luồng riêng (Fire and Forget)
                    _ = Task.Run(() => XuLyKhachHang(client));
                }
                catch (Exception ex)
                {
                    if (_dangChay) OnLog?.Invoke($"Lỗi tại cổng {port}: {ex.Message}");
                }
            }
        }

        // --- LOGIC XỬ LÝ KHÁCH HÀNG (Tách ra từ code cũ của m) ---
        private async Task XuLyKhachHang(TcpClient client)
        {
            ClientSession session = null;
            try
            {
                SslStream sslStream = new SslStream(client.GetStream(), false);
                await sslStream.AuthenticateAsServerAsync(_serverCert, false, System.Security.Authentication.SslProtocols.Tls13, false);

                session = new ClientSession(client, sslStream);

                // Đăng ký sự kiện chuyển tiếp Video
                session.OnVideoPacketReceived += (videoData) =>
                {
                    BroadcastVideoFrame(videoData);
                };

                // Đăng ký sự kiện chuyển tiếp Audio
                session.OnAudioPacketReceived += (audioData) =>
                {
                    BroadcastAudio(audioData);
                };

                // Thêm vào danh sách quản lý
                lock (_clients) { _clients.Add(session); }

                // Bắt đầu nhận dữ liệu
                await session.XuLyAsync();
            }
            catch { }
            finally
            {
                // Khi client ngắt kết nối thì xóa khỏi danh sách
                if (session != null)
                {
                    lock (_clients) { _clients.Remove(session); }
                }
            }
        }

        // --- HÀM MỚI: KIỂM TRA XEM IP NÀY CÓ ĐANG KẾT NỐI KHÔNG ---
        public int GetConnectedPort(string ipAddress)
        {
            lock (_clients)
            {
                foreach (var session in _clients)
                {
                    if (session.Client.Connected)
                    {
                        // Lấy IP của Client (Bỏ phần port phía sau, chỉ lấy IP)
                        string clientIp = ((IPEndPoint)session.Client.Client.RemoteEndPoint).Address.ToString();

                        if (clientIp == ipAddress)
                        {
                            // Lấy Cổng mà Client này đang kết nối vào (LocalEndPoint của Socket Server)
                            return ((IPEndPoint)session.Client.Client.LocalEndPoint).Port;
                        }
                    }
                }
            }
            return -1; // -1 nghĩa là không kết nối
        }
        public void BroadcastVideoFrame(byte[] imageBytes)
        {
            // Mã hóa Video (Type 2)
            byte[] encryptedData = AesHelper.Encrypt(imageBytes);

            lock (_clients)
            {
                foreach (var session in _clients)
                {
                    if (session.IsLoggedIn && session.Client.Connected)
                        session.GuiDuLieu(2, encryptedData);
                }
            }
        }

        public void BroadcastAudio(byte[] audioData)
        {
            // Gửi Audio (Type 3)
            lock (_clients)
            {
                foreach (var session in _clients)
                {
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