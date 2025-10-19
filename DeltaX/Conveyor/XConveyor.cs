using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Globalization;
using System.IO.Ports;
using System.Threading;


namespace DeltaX.Conveyor
{
    /// <summary>
    /// Lớp điều khiển băng tải X Conveyor qua RS232 (G-Code).
    /// Triển khai interface IConveyor.
    /// </summary>
    public class XConveyor : IConveyor, IDisposable
    {
        private readonly SerialPort _serialPort;
        private readonly object _portLock = new object(); // Lock để đảm bảo an toàn luồng

        private Thread _pollingThread;
        private volatile bool _stopPolling = false;
        private volatile bool _isConnected = false;
        private volatile ConveyorMode _currentMode;
        private double _currentPositionMm = 0;
        private double _currentSpeedMmPerSecond = 0;

        // Dùng để tính toán tốc độ
        private readonly Stopwatch _speedStopwatch = new Stopwatch();
        private double _lastPollPositionMm = 0;

        // --- Properties ---
        public bool IsConnected => _isConnected;
        public double CurrentPositionMm => _currentPositionMm;
        public double CurrentSpeedMmPerSecond => _currentSpeedMmPerSecond;
        public ConveyorMode CurrentMode => _currentMode;

        // --- Events ---
        public event Action<bool> ConnectionStatusChanged;
        public event Action<string> ErrorOccurred;
        public event Action<double> PositionUpdated;
        public event EventHandler<string> Messaged;

        // --- Constructor ---
        public XConveyor()
        {
            _serialPort = new SerialPort
            {
                NewLine = "\n",
                ReadTimeout = 500, // Timeout 500ms
                WriteTimeout = 500
            };
        }

        // --- Public Methods ---

        public bool Connect(string portName, int baudRate = 115200)
        {
            if (IsConnected) return true;

            try
            {
                _serialPort.PortName = portName;
                _serialPort.BaudRate = baudRate;
                _serialPort.Open();

                // 1. Xác thực đây là X Conveyor
                string response = SendCommandAndRead("M310 1");
                if (response?.ToLower() != "ok")
                {
                    throw new InvalidOperationException("Không thể cài đặt Serial Mode cho thiết bị này");
                }

                response = SendCommandAndRead("IsXConveyor"); // [cite: 4, 7]
                if (response != "YesXConveyor") // [cite: 5]
                {
                    //throw new InvalidOperationException("Thiết bị không phải là X Conveyor.");
                }

                // 2. Cấu hình chế độ ban đầu
                 if (!SetMode(ConveyorMode.Velocity)) // [cite: 17]
                 {
                     throw new InvalidOperationException("Không thể set Chế độ Velocity.");
                 }

                // 3. Cấu hình Encoder Mode (0 = Absolute) [cite: 79]
                SendCommandAndRead("M316 0"); // [cite: 83]

                // 4. Reset vị trí
                 //if (!ResetPosition()) // [cite: 94, 105]
                 //{
                 //    throw new InvalidOperationException("Không thể reset vị trí encoder.");
                 //}

                // 5. Khởi động luồng polling
                _isConnected = true;
                _stopPolling = false;
                _pollingThread = new Thread(EncoderPollingLoop)
                {
                    IsBackground = true,
                    Priority = ThreadPriority.Normal
                };
                _pollingThread.Start();

                ConnectionStatusChanged?.Invoke(true);
                return true;
            }
            catch (Exception ex)
            {
                ErrorOccurred?.Invoke($"Kết nối thất bại: {ex.Message}");
                if (_serialPort.IsOpen) _serialPort.Close();
                _isConnected = false;
                return false;
            }
        }

        public void Disconnect()
        {
            if (!IsConnected) return;

            try { Stop(); } catch { /* Bỏ qua lỗi khi ngắt kết nối */ }

            _stopPolling = true;
            _pollingThread?.Join(500); // Chờ luồng dừng

            try
            {
                if (_serialPort.IsOpen) _serialPort.Close();
            }
            catch (Exception ex)
            {
                ErrorOccurred?.Invoke($"Lỗi khi ngắt kết nối: {ex.Message}");
            }

            _isConnected = false;
            ConnectionStatusChanged?.Invoke(false);
        }

        public bool SetMode(ConveyorMode mode)
        {
            // Gửi M310 [value] 
            string response = SendCommandAndRead($"M310 {(int)mode}");
            bool success = response.ToLower().Contains("ok"); // Giả định có "ok"
            if (success)
            {
                _currentMode = mode;
            }
            return success;
        }

        public bool ResetPosition()
        {
            // Gửi M317 R [cite: 94, 105]
            string response = SendCommandAndRead("M317 R");

            // Giả định lệnh này cũng trả về "ok" hoặc một xác nhận
            bool success = response.ToLower().Contains("ok");
            if (success)
            {
                _currentPositionMm = 0;
                _lastPollPositionMm = 0;
                _currentSpeedMmPerSecond = 0;
                _speedStopwatch.Restart();
            }
            return success;
        }

        public bool Start(double speedMmPerSecond)
        {
            if (CurrentMode != ConveyorMode.Velocity)
            {
                ErrorOccurred?.Invoke("Không thể Start: Cần ở Chế độ Velocity (M310 2).");
                return false;
            }

            // Gửi M311 [value] (value = mm/s) [cite: 26, 28]
            string response = SendCommandAndRead($"M311 {speedMmPerSecond}");
            return response.ToLower().Contains("ok");
        }

        public bool Stop()
        {
            // Dừng bằng cách set tốc độ về 0 [cite: 26, 28]
            return Start(0);
        }

        public bool MoveToPosition(double positionMm, double speedMmPerSecond)
        {
            if (CurrentMode != ConveyorMode.Position)
            {
                ErrorOccurred?.Invoke("Không thể MoveToPosition: Cần ở Chế độ Position (M310 1).");
                return false;
            }

            // 1. Set tốc độ di chuyển M313 [value] [cite: 46, 48]
            string speedResponse = SendCommandAndRead($"M313 {speedMmPerSecond}");
            if (!speedResponse.ToLower().Contains("ok"))
            {
                ErrorOccurred?.Invoke("Không thể set tốc độ (M313).");
                return false;
            }

            // 2. Set vị trí đích M312 [value] [cite: 37, 39]
            string posResponse = SendCommandAndRead($"M312 {positionMm}");
            return posResponse.ToLower().Contains("ok");
        }

        // --- Private Methods ---

        /// <summary>
        /// Vòng lặp chạy trên luồng riêng để liên tục đọc vị trí.
        /// </summary>
        private void EncoderPollingLoop()
        {
            _speedStopwatch.Start();
            _lastPollPositionMm = 0;

            while (!_stopPolling)
            {
                try
                {
                    Thread.Sleep(100);
                    continue;

                    // Gửi M317 để lấy vị trí 
                    string response = SendCommandAndRead("M317");

                    // Phản hồi mong đợi: ">> P0:5.32" [cite: 98]
                    if (response.StartsWith(">> P0:"))
                    {
                        string valueStr = response.Substring(6).Trim();
                        if (double.TryParse(valueStr, NumberStyles.Float, CultureInfo.InvariantCulture, out double newPosMm))
                        {
                            long elapsedMs = _speedStopwatch.ElapsedMilliseconds;

                            // Tính tốc độ
                            double posChange = newPosMm - _lastPollPositionMm;
                            if (elapsedMs > 0)
                            {
                                _currentSpeedMmPerSecond = (posChange * 1000.0) / elapsedMs;
                            }

                            // Cập nhật giá trị
                            _currentPositionMm = newPosMm;
                            _lastPollPositionMm = newPosMm;
                            _speedStopwatch.Restart();

                            // Thông báo cho UI
                            PositionUpdated?.Invoke(newPosMm);
                        }
                    }

                    // Điều chỉnh thời gian nghỉ để đạt poll rate mong muốn
                    Thread.Sleep(20); // ~50Hz
                }
                catch (Exception ex)
                {
                    ErrorOccurred?.Invoke($"Lỗi polling: {ex.Message}");
                    if (!_serialPort.IsOpen)
                    {
                        _isConnected = false;
                        _stopPolling = true;
                        ConnectionStatusChanged?.Invoke(false);
                        ErrorOccurred?.Invoke("Mất kết nối cổng Serial.");
                    }
                    Thread.Sleep(500); // Chờ 500ms trước khi thử lại
                }
            }
            _speedStopwatch.Stop();
        }

        /// <summary>
        /// Phương thức cốt lõi, đảm bảo an toàn luồng khi gửi/nhận.
        /// </summary>
        private string SendCommandAndRead(string command)
        {
            if (!_serialPort.IsOpen)
            {
                throw new InvalidOperationException("Cổng Serial không mở.");
            }

            lock (_portLock)
            {
                try
                {
                    _serialPort.DiscardInBuffer();
                    _serialPort.WriteLine(command);

                    OnMessaged($">> [{_serialPort.PortName}] {command}");

                    // Đọc phản hồi. ReadLine() sẽ chờ đến khi gặp '\n'
                    return _serialPort.ReadLine().Trim('\r');
                }
                catch (TimeoutException)
                {
                    ErrorOccurred?.Invoke($"Timeout khi gửi lệnh: {command}");
                    return "error:timeout";
                }
                catch (Exception ex)
                {
                    ErrorOccurred?.Invoke($"Lỗi Serial: {ex.Message}");
                    // Lỗi nghiêm trọng, coi như mất kết nối
                    if (IsConnected) Disconnect();
                    return $"error:{ex.Message}";
                }
            }
        }

        private void OnMessaged(string message)
        {
            Messaged?.Invoke(this, message);
        }

        // --- IDisposable Implementation ---
        public void Dispose()
        {
            Disconnect();
            _serialPort?.Dispose();
        }
    }
}
