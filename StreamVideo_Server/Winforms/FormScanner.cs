using StreamVideo_Server.Network;
using System.Data;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace StreamVideo_Server.Winforms
{
    public partial class FormScanner : Form
    {
        private Button btnScan;
        private CheckBox chkAutoScan;
        private DataGridView dgvDevices;
        private ProgressBar progressBar;
        private Label lblStatus;
        private System.Windows.Forms.Timer _timerAutoScan;
        private bool _dangQuet = false;

        // Biến lưu trữ Server để hỏi thông tin
        private TcpServer _serverRef;

        public FormScanner(TcpServer server)
        {
            InitializeComponent();
            _serverRef = server;
            SetupUI();

            _timerAutoScan = new System.Windows.Forms.Timer();
            _timerAutoScan.Interval = 5000;
            _timerAutoScan.Tick += TimerAutoScan_Tick;
        }

        private void SetupUI()
        {
            this.Text = "Network Scanner & Monitor";
            this.Size = new Size(850, 550);
            this.StartPosition = FormStartPosition.CenterScreen;

            btnScan = new Button { Text = "QUÉT NGAY", Location = new Point(20, 20), Size = new Size(120, 40), BackColor = Color.Teal, ForeColor = Color.White, Font = new Font("Segoe UI", 10, FontStyle.Bold) };
            btnScan.Click += BtnScan_Click;
            this.Controls.Add(btnScan);

            chkAutoScan = new CheckBox { Text = "Tự động làm mới (5s)", Location = new Point(150, 30), AutoSize = true, Font = new Font("Segoe UI", 10) };
            chkAutoScan.CheckedChanged += ChkAutoScan_CheckedChanged;
            this.Controls.Add(chkAutoScan);

            progressBar = new ProgressBar { Location = new Point(320, 25), Size = new Size(270, 30) };
            this.Controls.Add(progressBar);

            lblStatus = new Label { Text = "Sẵn sàng...", Location = new Point(600, 30), AutoSize = true, Font = new Font("Segoe UI", 10) };
            this.Controls.Add(lblStatus);

            dgvDevices = new DataGridView { Location = new Point(20, 80), Size = new Size(790, 400), AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, ReadOnly = true, AllowUserToAddRows = false };
            dgvDevices.Columns.Add("IP", "IP Address");
            dgvDevices.Columns.Add("MAC", "MAC Address");
            dgvDevices.Columns.Add("Host", "Hostname");
            // Đổi tên cột cho ngắn gọn
            dgvDevices.Columns.Add("Port", "Port / Connection");
            dgvDevices.Columns.Add("Status", "Trạng thái");
            this.Controls.Add(dgvDevices);
        }

        private async void BtnScan_Click(object sender, EventArgs e) { await ThucHienQuet(); }
        private void ChkAutoScan_CheckedChanged(object sender, EventArgs e)
        {
            if (chkAutoScan.Checked) { _timerAutoScan.Start(); lblStatus.Text = "Auto scan ON..."; lblStatus.ForeColor = Color.Blue; }
            else { _timerAutoScan.Stop(); lblStatus.Text = "Auto scan OFF."; lblStatus.ForeColor = Color.Black; }
        }
        private async void TimerAutoScan_Tick(object sender, EventArgs e) { await ThucHienQuet(); }

        private async Task ThucHienQuet()
        {
            if (_dangQuet) return;
            _dangQuet = true;
            btnScan.Enabled = false;

            try
            {
                dgvDevices.Rows.Clear();
                string myIP = GetLocalIPAddress();
                if (myIP == "127.0.0.1") { lblStatus.Text = "Không có mạng LAN"; return; }

                string subnet = myIP.Substring(0, myIP.LastIndexOf('.'));
                lblStatus.Text = $"Đang quét dải {subnet}.1 - {subnet}.254 ...";
                progressBar.Value = 0; progressBar.Maximum = 254;

                List<Task> tasks = new List<Task>();
                for (int i = 1; i < 255; i++)
                {
                    string ip = $"{subnet}.{i}";
                    tasks.Add(Task.Run(async () => await CheckIP(ip)));
                }
                await Task.WhenAll(tasks);
                lblStatus.Text = $"Cập nhật: {DateTime.Now:HH:mm:ss}";
                lblStatus.ForeColor = Color.Green;
            }
            catch { }
            finally { _dangQuet = false; btnScan.Enabled = true; }
        }

        private async Task CheckIP(string ip)
        {
            Ping ping = new Ping();
            try
            {
                var reply = await ping.SendPingAsync(ip, 100);
                Invoke(new Action(() => { if (progressBar.Value < progressBar.Maximum) progressBar.Value++; }));

                if (reply.Status == IPStatus.Success)
                {
                    string mac = LanScanner.GetMacAddress(ip);
                    string host = await LanScanner.GetHostNameAsync(ip);

                    // --- LOGIC HIỂN THỊ CỔNG NGẮN GỌN ---
                    int connectedPort = -1;
                    if (_serverRef != null) connectedPort = _serverRef.GetConnectedPort(ip);

                    string portDisplay = "---";
                    string status = "Online";
                    bool isHighlight = false; // Biến để kiểm soát việc tô màu

                    // TRƯỜNG HỢP 1: Client đang kết nối
                    if (connectedPort > 0)
                    {
                        portDisplay = connectedPort.ToString(); // <--- Chỉ hiện số 9001
                        status = "CONNECTED";
                        isHighlight = true; // Tô xanh
                    }
                    // TRƯỜNG HỢP 2: Đây là Server
                    else if (ip == GetLocalIPAddress())
                    {
                        portDisplay = "9000, 9001, 9002"; // <--- Hiện danh sách cổng mở
                        status = "HOST";
                    }

                    Invoke(new Action(() =>
                    {
                        int rowId = dgvDevices.Rows.Add(ip, mac, host, portDisplay, status);

                        // Chỉ tô màu xanh cho dòng nào ĐANG KẾT NỐI (Client)
                        if (isHighlight)
                        {
                            dgvDevices.Rows[rowId].DefaultCellStyle.BackColor = Color.LightGreen;
                            dgvDevices.Rows[rowId].DefaultCellStyle.Font = new Font("Segoe UI", 9, FontStyle.Bold);
                        }
                        // Tô màu vàng nhạt cho Server để dễ phân biệt
                        else if (status == "HOST")
                        {
                            dgvDevices.Rows[rowId].DefaultCellStyle.BackColor = Color.LightYellow;
                        }
                    }));
                }
            }
            catch { }
        }

        private string GetLocalIPAddress()
        {
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if ((ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 || ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet) && ni.OperationalStatus == OperationalStatus.Up)
                {
                    string name = ni.Description.ToLower();
                    if (name.Contains("vmware") || name.Contains("radmin") || name.Contains("virtual") || name.Contains("vpn")) continue;
                    foreach (UnicastIPAddressInformation ip in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ip.Address.AddressFamily == AddressFamily.InterNetwork) return ip.Address.ToString();
                    }
                }
            }
            return "127.0.0.1";
        }
    }
}