using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Timers;

namespace DeltaX.Encoder
{
    // <summary>
    /// Lớp Encoder "ẢO" dùng cho mục đích mô phỏng, gỡ lỗi và phát triển.
    /// Nó giả lập một băng tải đang chạy với tốc độ có thể điều chỉnh.
    /// </summary>
    public class ConveyorEncoderVirtual : IConveyorEncoder, IDisposable
    {
        private Timer _simulationTimer;
        private long _currentPulseValue = 0;
        private double _speedPulsesPerSecond = 0;
        private bool _isConnected = false;
        private readonly object _lock = new object(); // Dùng để đảm bảo thread-safe

        // Thời gian cập nhật mô phỏng (ms). 10ms = 100Hz
        private const int SIMULATION_INTERVAL_MS = 10;

        public bool IsConnected
        {
            get { return _isConnected; }
            private set
            {
                if (_isConnected != value)
                {
                    _isConnected = value;
                    ConnectionStatusChanged?.Invoke(_isConnected);
                }
            }
        }

        public long CurrentPulseValue
        {
            get
            {
                lock (_lock)
                {
                    return _currentPulseValue;
                }
            }
        }

        public double SpeedPulsesPerSecond
        {
            get { return _speedPulsesPerSecond; }
            set
            {
                // Cho phép UI điều chỉnh tốc độ mô phỏng
                _speedPulsesPerSecond = value;
            }
        }

        public event Action<bool> ConnectionStatusChanged;
        public event Action<string> ErrorOccurred;

        public ConveyorEncoderVirtual()
        {
            _simulationTimer = new Timer(SIMULATION_INTERVAL_MS);
            _simulationTimer.Elapsed += OnTimerTick;
            _simulationTimer.AutoReset = true;
        }

        /// <summary>
        /// Logic cốt lõi của bộ mô phỏng.
        /// </summary>
        private void OnTimerTick(object sender, ElapsedEventArgs e)
        {
            try
            {
                // Tính toán số xung tăng thêm trong khoảng thời gian này
                double pulsesToAdd = SpeedPulsesPerSecond * (SIMULATION_INTERVAL_MS / 1000.0);

                lock (_lock)
                {
                    // Cộng dồn giá trị xung
                    _currentPulseValue += (long)Math.Round(pulsesToAdd);
                }
            }
            catch (Exception ex)
            {
                ErrorOccurred?.Invoke($"Lỗi mô phỏng: {ex.Message}");
            }
        }

        public bool Connect()
        {
            if (IsConnected) return true;

            // Giả lập kết nối thành công
            _simulationTimer.Start();
            IsConnected = true;
            return true;
        }

        public void Disconnect()
        {
            if (!IsConnected) return;

            _simulationTimer.Stop();
            IsConnected = false;
        }

        public void ResetCounter()
        {
            lock (_lock)
            {
                _currentPulseValue = 0;
            }
        }

        public void Dispose()
        {
            // Đảm bảo timer được giải phóng khi không dùng nữa
            _simulationTimer?.Stop();
            _simulationTimer?.Dispose();
        }
    }
}
