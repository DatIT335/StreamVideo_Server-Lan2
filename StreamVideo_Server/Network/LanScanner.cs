using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;

namespace StreamVideo_Server.Network
{
    public class DeviceInfo
    {
        public string IP { get; set; }
        public string MAC { get; set; }
        public string HostName { get; set; }
        public string Ports { get; set; }
        public string Status { get; set; }
    }

    public static class LanScanner
    {
        // Import thư viện Windows để lấy MAC Address (ARP)
        [DllImport("iphlpapi.dll", ExactSpelling = true)]
        public static extern int SendARP(int DestIP, int SrcIP, byte[] pMacAddr, ref uint PhyAddrLen);

        public static string GetMacAddress(string ipAddress)
        {
            try
            {
                IPAddress dst = IPAddress.Parse(ipAddress);
                byte[] macAddr = new byte[6];
                uint macAddrLen = (uint)macAddr.Length;

                // Chuyển IP sang int
                byte[] ipBytes = dst.GetAddressBytes();
                int ipInt = BitConverter.ToInt32(ipBytes, 0);

                if (SendARP(ipInt, 0, macAddr, ref macAddrLen) != 0)
                    return "Không tìm thấy";

                string[] str = new string[(int)macAddrLen];
                for (int i = 0; i < macAddrLen; i++)
                    str[i] = macAddr[i].ToString("x2");

                return string.Join(":", str).ToUpper();
            }
            catch { return "Lỗi"; }
        }

        public static async Task<string> GetHostNameAsync(string ipAddress)
        {
            try
            {
                var hostEntry = await Dns.GetHostEntryAsync(ipAddress);
                return hostEntry.HostName;
            }
            catch { return "N/A"; }
        }

        public static async Task<string> ScanPortsAsync(string ip)
        {
            int[] commonPorts = { 80, 443, 8080, 21, 22, 3389, 9000, 9001, 9002 }; // Web, FTP, SSH, RDP, Stream
            List<string> openPorts = new List<string>();

            var tasks = commonPorts.Select(async port =>
            {
                using (var tcpClient = new TcpClient())
                {
                    try
                    {
                        var connectTask = tcpClient.ConnectAsync(ip, port);
                        // Timeout 200ms cho nhanh
                        if (await Task.WhenAny(connectTask, Task.Delay(200)) == connectTask)
                        {
                            if (tcpClient.Connected) openPorts.Add(port.ToString());
                        }
                    }
                    catch { }
                }
            });

            await Task.WhenAll(tasks);
            return openPorts.Count > 0 ? string.Join(", ", openPorts) : "None";
        }
    }
}