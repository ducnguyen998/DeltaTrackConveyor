using DeltaX.Conveyor;
using DeltaX.Robot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO.Ports;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace DeltaTrackConveyor
{
    public partial class ControllerWindow : Window
    {
        private IDeltaRobot _robot;
        private IConveyor _conveyor;

        private readonly SolidColorBrush _redBrush = new SolidColorBrush(Colors.Red);
        private readonly SolidColorBrush _greenBrush = new SolidColorBrush(Colors.Green);
        private readonly SolidColorBrush _grayBrush = new SolidColorBrush(Colors.Gray);

        public ControllerWindow()
        {
            InitializeComponent();

            // Khởi tạo các đối tượng điều khiển
            _robot = new DeltaX2Robot();
            _conveyor = new XConveyor();

            _robot.Messaged += OnMessaged;
            _conveyor.Messaged += OnMessaged;
        }



        #region Window Load / Close

        private void ControllerWindow_Loaded(object sender, RoutedEventArgs e)
        {
            // Tải danh sách cổng COM
            RefreshComPorts();

            // Tải chế độ băng tải
            cmbConveyorMode.ItemsSource = Enum.GetValues(typeof(ConveyorMode));
            cmbConveyorMode.SelectedItem = ConveyorMode.Velocity;

            // Đăng ký sự kiện
            SubscribeToEvents();
        }

        private void ControllerWindow_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            // Đảm bảo ngắt kết nối an toàn
            _robot?.Disconnect();
            _conveyor?.Disconnect();
        }

        private void OnMessaged(object sender, string e)
        {
            Log(e);
        }

        private void SubscribeToEvents()
        {
            // Robot Events
            _robot.ConnectionStatusChanged += (isConnected) => UpdateUI(() =>
            {
                statusRobot.Fill = isConnected ? _greenBrush : _redBrush;
                btnRobotConnect.Content = isConnected ? "Disconnect" : "Connect";
                Log(isConnected ? "Robot đã kết nối." : "Robot đã ngắt kết nối.");
            });
            _robot.PositionUpdated += (pos) => UpdateUI(() =>
            {
                lblRobotPosition.Text = $"X: {pos.X:F2}, Y: {pos.Y:F2}, Z: {pos.Z:F2}";
            });
            _robot.ErrorOccurred += (errMsg) => Log($"LỖI ROBOT: {errMsg}");

            // Conveyor Events
            _conveyor.ConnectionStatusChanged += (isConnected) => UpdateUI(() =>
            {
                statusConveyor.Fill = isConnected ? _greenBrush : _redBrush;
                btnConveyorConnect.Content = isConnected ? "Disconnect" : "Connect";
                Log(isConnected ? "Băng tải đã kết nối." : "Băng tải đã ngắt kết nối.");
            });
            _conveyor.PositionUpdated += (pos) => UpdateUI(() =>
            {
                lblConveyorPosition.Text = $"Position: {pos:F2} mm | Speed: {_conveyor.CurrentSpeedMmPerSecond:F2} mm/s";
            });
            _conveyor.ErrorOccurred += (errMsg) => Log($"LỖI BĂNG TẢI: {errMsg}");
        }

        private void RefreshComPorts()
        {
            string[] ports = SerialPort.GetPortNames();
            cmbRobotPort.ItemsSource = ports;
            cmbConveyorPort.ItemsSource = ports;
            if (ports.Length > 0)
            {
                cmbRobotPort.SelectedIndex = 0;
            }
            if (ports.Length > 1)
            {
                cmbConveyorPort.SelectedIndex = 1;
            }
            else if (ports.Length > 0)
            {
                cmbConveyorPort.SelectedIndex = 0;
            }
        }

        #endregion

        #region Robot Control Handlers

        private void btnRobotConnect_Click(object sender, RoutedEventArgs e)
        {
            if (_robot.IsConnected)
            {
                _robot.Disconnect();
            }
            else
            {
                if (cmbRobotPort.SelectedItem == null)
                {
                    Log("Vui lòng chọn cổng COM cho Robot.");
                    return;
                }
                string port = cmbRobotPort.SelectedItem.ToString();
                if (!_robot.Connect(port))
                {
                    Log($"Không thể kết nối Robot trên {port}.");
                }
            }
        }

        private void btnRobotHome_Click(object sender, RoutedEventArgs e)
        {
            Log("Đang Homing Robot...");
            if (!_robot.Home()) // [cite: 351]
            {
                Log("Lỗi khi Homing.");
            }
            else
            {
                Log("Robot Homing hoàn tất.");
            }
        }

        private void btnRobotJog_Click(object sender, RoutedEventArgs e)
        {
            if (!TryParseDouble(txtRobotJogStep.Text, out double step)) return;

            RobotPosition currentPos = _robot.CurrentPosition;
            RobotPosition targetPos = currentPos;

            string buttonName = (sender as Button).Name;
            switch (buttonName)
            {
                case "btnRobotJogXPos": targetPos.X += step; break;
                case "btnRobotJogXNeg": targetPos.X -= step; break;
                case "btnRobotJogYPos": targetPos.Y += step; break;
                case "btnRobotJogYNeg": targetPos.Y -= step; break;
                case "btnRobotJogZPos": targetPos.Z += step; break;
                case "btnRobotJogZNeg": targetPos.Z -= step; break;
            }

            Log($"Jogging to {targetPos}");
            _robot.MoveTo(targetPos.X, targetPos.Y, targetPos.Z); // [cite: 241, 244]
        }

        private void btnRobotGripOn_Click(object sender, RoutedEventArgs e)
        {
            Log("Gripper ON (M03)");
            _robot.SetGripper(true); // [cite: 387]
        }

        private void btnRobotGripOff_Click(object sender, RoutedEventArgs e)
        {
            Log("Gripper OFF (M05)");
            _robot.SetGripper(false); // [cite: 400]
        }

        #endregion

        #region Conveyor Control Handlers

        private void btnConveyorConnect_Click(object sender, RoutedEventArgs e)
        {
            if (_conveyor.IsConnected)
            {
                _conveyor.Disconnect();
            }
            else
            {
                if (cmbConveyorPort.SelectedItem == null)
                {
                    Log("Vui lòng chọn cổng COM cho Băng tải.");
                    return;
                }
                string port = cmbConveyorPort.SelectedItem.ToString();
                if (!_conveyor.Connect(port))
                {
                    Log($"Không thể kết nối Băng tải trên {port}.");
                }
            }
        }

        private void cmbConveyorMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cmbConveyorMode.SelectedItem != null && _conveyor.IsConnected)
            {
                var mode = (ConveyorMode)cmbConveyorMode.SelectedItem;
                Log($"Setting Conveyor Mode to {mode}...");
                _conveyor.SetMode(mode); // [cite: 13]
            }
        }

        private void btnConveyorReset_Click(object sender, RoutedEventArgs e)
        {
            Log("Resetting Conveyor Position (M317 R)...");
            _conveyor.ResetPosition(); // [cite: 94, 102]
        }

        private void btnConveyorStart_Click(object sender, RoutedEventArgs e)
        {
            if (!TryParseDouble(txtConveyorSpeed.Text, out double speed)) return;
            Log($"Starting Conveyor at {speed} mm/s (M311)...");
            _conveyor.Start(speed); // [cite: 26, 30]
        }

        private void btnConveyorStop_Click(object sender, RoutedEventArgs e)
        {
            Log("Stopping Conveyor (M311 0)...");
            _conveyor.Stop();
        }

        private void btnConveyorMove_Click(object sender, RoutedEventArgs e)
        {
            if (!TryParseDouble(txtConveyorPosition.Text, out double pos)) return;
            if (!TryParseDouble(txtConveyorMoveSpeed.Text, out double speed)) return;

            Log($"Moving Conveyor to {pos} mm at {speed} mm/s (M312/M313)...");
            _conveyor.MoveToPosition(pos, speed); // [cite: 37, 46]
        }

        #endregion

        #region Helpers

        private bool TryParseDouble(string text, out double value)
        {
            if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            {
                return true;
            }
            Log($"LỖI: '{text}' không phải là một số hợp lệ.");
            value = 0;
            return false;
        }

        private void Log(string message)
        {
            string timestamp = DateTime.Now.ToString("HH:mm:ss.fff");
            UpdateUI(() =>
            {
                txtLog.AppendText($"[{timestamp}] {message}\n");
                txtLog.ScrollToEnd();
            });
        }

        private void UpdateUI(Action action)
        {
            // Đảm bảo cập nhật UI trên luồng chính
            Dispatcher.Invoke(action);
        }

        #endregion
    }
}
