using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Globalization;
using System.IO.Ports;
using System.Threading;

namespace DeltaX.Robot
{
    /// <summary>
    /// Lớp điều khiển Robot Delta X 2 qua Serial Port (G-Code).
    /// </summary>
    public class DeltaX2Robot : IDeltaRobot, IDisposable
    {
        private readonly SerialPort _serialPort;
        private readonly object _portLock = new object();

        private Thread _pollingThread;
        private volatile bool _stopPolling = false;
        private volatile bool _isConnected = false;
        private RobotPosition _currentPosition;

        // --- Properties ---
        public bool IsConnected => _isConnected;
        public RobotPosition CurrentPosition => _currentPosition;

        // --- Events ---
        public event Action<bool> ConnectionStatusChanged;
        public event Action<string> ErrorOccurred;
        public event Action<RobotPosition> PositionUpdated;
        public event EventHandler<string> Messaged;

        // --- Constructor ---
        public DeltaX2Robot()
        {
            _serialPort = new SerialPort
            {
                NewLine = "\n",
                ReadTimeout = 1000,
                WriteTimeout = 1000
            };
        }

        // --- Connection ---
        public bool Connect(string portName, int baudRate = 115200)
        {
            if (IsConnected) return true;

            try
            {
                _serialPort.PortName = portName;
                _serialPort.BaudRate = baudRate;
                _serialPort.Open();

                // Chờ robot khởi động và gửi 'start' hoặc 'ok'
                // Đọc và xóa mọi dữ liệu khởi động
                Thread.Sleep(500); // Chờ bootloader
                _serialPort.ReadExisting();

                _isConnected = _serialPort.IsOpen;

                // Cài đặt các chế độ mặc định
                 if (!SendCommand("G90")) // Set Absolute Mode [cite: 352, 356]
                    throw new InvalidOperationException("Không thể set G90 (Absolute Mode).");

                 if (!SetEndEffector(EndEffectorType.Gripper)) // Giả định dùng Gripper [cite: 494]
                    throw new InvalidOperationException("Không thể set M360 (End Effector).");

                _isConnected = true;
                _stopPolling = false;

                // Khởi động luồng đọc vị trí
                _pollingThread = new Thread(PositionPollingLoop)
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

            _stopPolling = true;
            _pollingThread?.Join(500);

            try
            {
                if (_serialPort.IsOpen)
                {
                    SendCommand("M84"); // Tắt động cơ [cite: 401, 403]
                    _serialPort.Close();
                }
            }
            catch (Exception ex)
            {
                ErrorOccurred?.Invoke($"Lỗi khi ngắt kết nối: {ex.Message}");
            }

            _isConnected = false;
            ConnectionStatusChanged?.Invoke(false);
        }

        // --- Core Methods ---
        public bool Home()
        {
            // G28 có thể mất nhiều thời gian, tăng timeout
            return SendCommand("G28", 30000); // [cite: 347]
        }

        public bool MoveTo(double x, double y, double z, double? speedMmPerSec = null)
        {
            // G01 X<pos> Y<pos> Z<pos> F<rate> [cite: 236, 241, 246, 248, 249]
            StringBuilder sb = new StringBuilder("G01");
            CultureInfo ci = CultureInfo.InvariantCulture;

            sb.Append($" X{x.ToString("F3", ci)}");
            sb.Append($" Y{y.ToString("F3", ci)}");
            sb.Append($" Z{z.ToString("F3", ci)}");

            if (speedMmPerSec.HasValue)
            {
                sb.Append($" F{speedMmPerSec.Value.ToString("F1", ci)}"); // F là mm/s [cite: 258]
        }

            return SendCommand(sb.ToString());
        }

        public bool StreamMove(double x, double y, double z, double? speedMmPerSec = null)
        {
            // Đối với G-Code, "streaming" chính là gửi lệnh G01 liên tục.
            // Firmware sẽ tự động xếp hàng và thực hiện mượt mà[cite: 238].
            return MoveTo(x, y, z, speedMmPerSec);
        }

        public bool SetGripper(bool on, int? value = null)
        {
            if (on)
            {
                // M03 [S<value>] [cite: 383, 387, 389]
                return SendCommand(value.HasValue ? $"M03 S{value}" : "M03");
            }
            else
            {
                // M05 [cite: 396]
                return SendCommand("M05");
            }
        }

        public bool Wait(int milliseconds)
        {
            // G04 P<time> [cite: 300, 304, 306]
            return SendCommand($"G04 P{milliseconds}");
        }

        // --- Configuration ---
        public bool SetAcceleration(double accelMmPerSec2)
        {
            // M204 A<value> [cite: 444, 447, 450]
            return SendCommand($"M204 A{accelMmPerSec2.ToString("F1", CultureInfo.InvariantCulture)}");
        }

        public bool SetJerk(double jerkMmPerSec)
        {
            // M205 S<value> (Begin/End Velocity) [cite: 453, 457, 459]
            return SendCommand($"M205 S{jerkMmPerSec.ToString("F1", CultureInfo.InvariantCulture)}");
        }

        public bool SetEndEffector(EndEffectorType effector)
        {
            // M360 E<value> [cite: 486, 490]
            return SendCommand($"M360 E{(int)effector}");
        }

        // --- Communication ---
        public bool SendCommand(string gcode)
        {
            // Timeout mặc định cho các lệnh nhanh
            return SendCommand(gcode, _serialPort.ReadTimeout);
        }

        private bool SendCommand(string gcode, int readTimeout)
        {
            if (!IsConnected)
            {
                ErrorOccurred?.Invoke("Không thể gửi lệnh: Robot chưa kết nối.");
                return false;
            }

            lock (_portLock)
            {
                try
                {
                    _serialPort.ReadTimeout = readTimeout;
                    _serialPort.DiscardInBuffer();
                    _serialPort.WriteLine(gcode);

                    OnMessaged($">> [{_serialPort.PortName}] {gcode}");

                    string response = "";
                    // Đọc cho đến khi gặp "ok"
                    while (true)
                    {
                        response = _serialPort.ReadLine();
                        if (response == null) throw new TimeoutException("Không nhận được phản hồi.");

                        response = response.Trim();
                        if (response.ToLower() == "ok")
                        {
                            return true; // Thành công
                        }
                        if (response.ToLower().StartsWith("error"))
                        {
                            ErrorOccurred?.Invoke($"Lỗi G-Code: {response} (Lệnh: {gcode})");
                            return false; // Lỗi
                        }
                        // Bỏ qua các dòng 'echo' hoặc debug khác
                    }
                }
                catch (Exception ex)
                {
                    ErrorOccurred?.Invoke($"Lỗi giao tiếp: {ex.Message} (Lệnh: {gcode})");
                    if (ex is UnauthorizedAccessException || ex is InvalidOperationException)
                    {
                        // Lỗi cổng COM nghiêm trọng
                        Disconnect();
                    }
                    return false;
                }
            }
        }

        // --- Background Polling ---
        private void PositionPollingLoop()
        {
            while (!_stopPolling)
            {
                if (!_isConnected || !_serialPort.IsOpen)
                {
                    Thread.Sleep(500);
                    continue;
                }

                try
                {
                    string response;
                    lock (_portLock)
                    {
                        _serialPort.ReadTimeout = 500;
                        _serialPort.DiscardInBuffer();
                        _serialPort.WriteLine("G93"); // G93: Get Current Position [cite: 367, 371]

                        // Phản hồi mong đợi: "31, 43, -270" [cite: 373, 381]
                        response = _serialPort.ReadLine();

                        // Đọc dòng 'x,y,z'
                        string[] xyz = response.Split(',');
                        if (xyz?.Count() != 3)
                        {
                            // Thử đọc lại nếu bị trễ
                            response = _serialPort.ReadLine();
                            xyz = response.Split(',');
                            if (xyz?.Count() != 3)
                                throw new InvalidOperationException($"Phản hồi G93 không hợp lệ: {response} | {false}");
                        }
                    }

                    // Phân tích cú pháp: "31, 43, -270"
                    string[] parts = response.Split(',');
                    if (parts.Length == 3)
                    {
                        CultureInfo ci = CultureInfo.InvariantCulture;
                        double x = double.Parse(parts[0].Trim(), ci);
                        double y = double.Parse(parts[1].Trim(), ci);
                        double z = double.Parse(parts[2].Trim(), ci);

                        _currentPosition = new RobotPosition(x, y, z);
                        PositionUpdated?.Invoke(_currentPosition);
                    }
                }
                catch (Exception ex)
                {
                    //ErrorOccurred?.Invoke($"Lỗi đọc vị trí: {ex.Message}");
                    if (ex is UnauthorizedAccessException || ex is InvalidOperationException)
                    {
                        // Lỗi cổng COM nghiêm trọng
                        Disconnect();
                    }
                }

                Thread.Sleep(50); // Tần suất Polling ~20Hz
            }
        }

        private void OnMessaged(string message)
        {
            Messaged?.Invoke(this, message);
        }

        // --- IDisposable ---
        public void Dispose()
        {
            Disconnect();
            _serialPort?.Dispose();
        }
    }
}
