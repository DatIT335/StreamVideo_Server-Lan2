using StreamVideo_Server.Network;
using System;
using System.Drawing;
using System.Windows.Forms;
using AForge.Video;
using AForge.Video.DirectShow;
using NAudio.Wave;

namespace StreamVideo_Server.Winforms
{
    public partial class FormMain : Form
    {
        private TcpServer _server;
        // Các biến Camera/Mic của Server không cần dùng nữa -> Để đó hoặc xóa cũng được
        private FilterInfoCollection _filterInfoCollection;
        private VideoCaptureDevice _videoCaptureDevice;
        private WaveInEvent _waveIn;

        public FormMain()
        {
            InitializeComponent();
        }

        private void FormMain_Load(object sender, EventArgs e) { }

        private async void btnStart_Click(object sender, EventArgs e)
        {
            try
            {
                
                _server = new TcpServer(9000);
                _server.OnLog += GhiLog;

             

                lblStatus.Text = "Trạng thái: ĐANG CHẠY (Chế độ Relay - Không Cam/Mic)";
                lblStatus.ForeColor = Color.Green;
                btnStart.Enabled = false;
                btnStop.Enabled = true;

                await _server.BatDauAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi: " + ex.Message);
            }
        }

        // --- CÁC HÀM XỬ LÝ VIDEO/AUDIO CỦA SERVER: TẠM THỜI VÔ HIỆU HÓA ---
        private void Video_NewFrame(object sender, NewFrameEventArgs eventArgs)
        {
            // Không làm gì cả vì Server không stream nữa
        }

        private void Audio_DataAvailable(object sender, WaveInEventArgs e)
        {
            // Không làm gì cả
        }

        private void btnStop_Click(object sender, EventArgs e)
        {
            // Code tắt Mic (Giữ nguyên để tránh lỗi null nếu lỡ có bật)
            if (_waveIn != null)
            {
                try { _waveIn.StopRecording(); } catch { }
                _waveIn.Dispose();
                _waveIn = null;
            }

            // Code tắt Cam
            if (_videoCaptureDevice != null && _videoCaptureDevice.IsRunning)
            {
                _videoCaptureDevice.SignalToStop();
                _videoCaptureDevice = null;
            }

            _server?.Dung();
            lblStatus.Text = "Trạng thái: ĐÃ DỪNG";
            lblStatus.ForeColor = Color.Red;
            btnStart.Enabled = true;
            btnStop.Enabled = false;
        }

        private void btnScanNetwork_Click(object sender, EventArgs e)
        {
            FormScanner scanForm = new FormScanner(_server);
            scanForm.Show();
        }

        private void GhiLog(string msg)
        {
            try
            {
                if (InvokeRequired) { Invoke(new Action<string>(GhiLog), msg); return; }
                lstLog.Items.Add(msg);
            }
            catch { }
        }
    }
}