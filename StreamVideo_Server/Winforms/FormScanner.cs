using StreamVideo_Server.Network;
using System.Data;
using System.Net;
using System.Net.NetworkInformation;

namespace StreamVideo_Server.Winforms
{
    public partial class FormScanner : Form
    {
        private Button btnScan;
        private DataGridView dgvDevices;
        private ProgressBar progressBar;
        private Label lblStatus;

        public FormScanner()
        {
            InitializeComponent();
            SetupUI();
        }

        private void SetupUI()
        {
            this.Text = "Network Scanner (Quản trị mạng LAN)";
            this.Size = new Size(800, 500);
            this.StartPosition = FormStartPosition.CenterScreen;

            // Nút Quét
            btnScan = new Button { Text = "BẮT ĐẦU QUÉT", Location = new Point(20, 20), Size = new Size(150, 40), BackColor = Color.Teal, ForeColor = Color.White, Font = new Font("Segoe UI", 10, FontStyle.Bold) };
            btnScan.Click += BtnScan_Click;
            this.Controls.Add(btnScan);

            // Progress Bar
            progressBar = new ProgressBar { Location = new Point(190, 25), Size = new Size(400, 30) };
            this.Controls.Add(progressBar);

            // Label Status
            lblStatus = new Label { Text = "Sẵn sàng...", Location = new Point(600, 30), AutoSize = true, Font = new Font("Segoe UI", 10) };
            this.Controls.Add(lblStatus);

            // DataGridView
            dgvDevices = new DataGridView { Location = new Point(20, 80), Size = new Size(740, 360), AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, ReadOnly = true, AllowUserToAddRows = false };
            dgvDevices.Columns.Add("IP", "IP Address");
            dgvDevices.Columns.Add("MAC", "MAC Address");
            dgvDevices.Columns.Add("Host", "Hostname");
            dgvDevices.Columns.Add("Ports", "Open Ports");
            dgvDevices.Columns.Add("Status", "Status");
            this.Controls.Add(dgvDevices);
        }

        private async void BtnScan_Click(object sender, EventArgs e)
        {
            btnScan.Enabled = false;
            dgvDevices.Rows.Clear();
            string myIP = GetLocalIPAddress();
            string subnet = myIP.Substring(0, myIP.LastIndexOf('.')); // Lấy 192.168.1

            lblStatus.Text = $"Đang quét dải {subnet}.1 - {subnet}.254 ...";
            progressBar.Value = 0;
            progressBar.Maximum = 254;

            List<Task> tasks = new List<Task>();

            // Quét song song 254 IP
            for (int i = 1; i < 255; i++)
            {
                string ip = $"{subnet}.{i}";
                tasks.Add(Task.Run(async () => await CheckIP(ip)));
            }

            await Task.WhenAll(tasks);

            lblStatus.Text = "Hoàn tất!";
            lblStatus.ForeColor = Color.Green;
            btnScan.Enabled = true;
            MessageBox.Show("Đã quét xong mạng LAN!", "Thông báo");
        }

        private async Task CheckIP(string ip)
        {
            Ping ping = new Ping();
            try
            {
                var reply = await ping.SendPingAsync(ip, 100); // Ping timeout 100ms
                Invoke(new Action(() => progressBar.Value++));

                if (reply.Status == IPStatus.Success)
                {
                    // Nếu Ping thấy -> Lấy thêm thông tin (MAC, Host, Port)
                    string mac = LanScanner.GetMacAddress(ip);
                    string host = await LanScanner.GetHostNameAsync(ip);
                    string ports = await LanScanner.ScanPortsAsync(ip); // Quét cổng

                    Invoke(new Action(() =>
                    {
                        dgvDevices.Rows.Add(ip, mac, host, ports, "Online");
                    }));
                }
            }
            catch { }
        }

        private string GetLocalIPAddress()
        {
            var host = Dns.GetHostEntry(Dns.GetHostName());
            foreach (var ip in host.AddressList)
            {
                if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                    return ip.ToString();
            }
            return "192.168.1.1";
        }
    }
}