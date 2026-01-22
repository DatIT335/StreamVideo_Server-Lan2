using StreamVideo_Server.Common;
using StreamVideo_Server.Database;
using StreamVideo_Server.DTO;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Net.Security;

namespace StreamVideo_Server.Network
{
    public class ClientSession
    {
        public TcpClient Client { get; private set; }
        private SslStream _sslStream;
        private BinaryReader _reader;
        private BinaryWriter _writer;

        public bool IsLoggedIn { get; private set; } = false;
        public string Username { get; private set; } = "";

        // --- THÊM 2 SỰ KIỆN NÀY ---
        public event Action<byte[]> OnVideoPacketReceived;
        public event Action<byte[]> OnAudioPacketReceived;

        public ClientSession(TcpClient client, SslStream sslStream)
        {
            Client = client;
            _sslStream = sslStream;
            _reader = new BinaryReader(_sslStream);
            _writer = new BinaryWriter(_sslStream);
        }

        public async Task XuLyAsync()
        {
            try
            {
                while (Client.Connected)
                {
                    int length = _reader.ReadInt32();
                    byte type = _reader.ReadByte();
                    byte[] payload = _reader.ReadBytes(length);

                    if (type == 1) // LOGIN
                    {
                        string json = Encoding.UTF8.GetString(payload);
                        ProcessJsonRequest(json);
                    }
                    else if (type == 2) // VIDEO (CLIENT GỬI LÊN)
                    {
                        // Kích hoạt sự kiện để TcpServer biết mà Broadcast
                        OnVideoPacketReceived?.Invoke(payload);
                    }
                    else if (type == 3) // AUDIO (CLIENT GỬI LÊN)
                    {
                        OnAudioPacketReceived?.Invoke(payload);
                    }
                }
            }
            catch
            {
                XuLyLogout();
            }
            finally
            {
                try { _sslStream.Close(); Client.Close(); } catch { }
            }
        }

        private void ProcessJsonRequest(string json)
        {
            try
            {
                var request = JsonSerializer.Deserialize<BaseRequestDTO>(json);
                if (request.Type == RequestType.LOGIN) XuLyLogin(request.Payload);
                else if (request.Type == RequestType.LOGOUT) XuLyLogout();
            }
            catch { }
        }

        private void XuLyLogin(string payload)
        {
            var login = JsonSerializer.Deserialize<LoginRequestDTO>(payload);
            UserRepository repo = new UserRepository();
            bool hopLe = repo.KiemTraDangNhap(login.TenDangNhap, login.MatKhau);

            if (hopLe)
            {
                IsLoggedIn = true;
                Username = login.TenDangNhap;
                string ipClient = Client.Client.RemoteEndPoint?.ToString();
                repo.GhiLichSu(Username, "Đăng nhập", ipClient);
            }

            var response = new LoginResponseDTO
            {
                ThanhCong = hopLe,
                ThongBao = hopLe ? "Thành công" : "Sai thông tin"
            };
            GuiDuLieu(1, Encoding.UTF8.GetBytes(JsonSerializer.Serialize(response)));
        }

        private void XuLyLogout()
        {
            if (IsLoggedIn)
            {
                UserRepository repo = new UserRepository();
                repo.GhiLichSu(Username, "Đăng xuất", Client.Client.RemoteEndPoint?.ToString());
                IsLoggedIn = false;
                Username = "";
            }
        }

        public void GuiDuLieu(byte type, byte[] data)
        {
            try
            {
                lock (_writer)
                {
                    _writer.Write((int)data.Length);
                    _writer.Write(type);
                    _writer.Write(data);
                    _writer.Flush();
                }
            }
            catch { }
        }
    }
}