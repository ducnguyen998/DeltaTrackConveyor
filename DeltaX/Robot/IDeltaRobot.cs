using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DeltaX.Robot
{
    using System;

    /// <summary>
    /// Giao diện chuẩn hóa để điều khiển một Robot Delta.
    /// </summary>
    public interface IDeltaRobot
    {
        /// <summary>
        /// Trạng thái kết nối hiện tại.
        /// </summary>
        bool IsConnected { get; }

        /// <summary>
        /// Vị trí X,Y,Z hiện tại của robot.
        /// (Được cập nhật liên tục bởi một luồng nền).
        /// </summary>
        RobotPosition CurrentPosition { get; }

        /// <summary>
        /// Sự kiện được kích hoạt khi trạng thái kết nối thay đổi.
        /// </summary>
        event Action<bool> ConnectionStatusChanged;

        /// <summary>
        /// Sự kiện được kích hoạt khi có lỗi giao tiếp hoặc G-Code.
        /// </summary>
        event Action<string> ErrorOccurred;

        /// <summary>
        /// Sự kiện được kích hoạt khi vị trí robot được cập nhật.
        /// </summary>
        event Action<RobotPosition> PositionUpdated;

        /// <summary>
        /// Kết nối với robot qua cổng COM.
        /// </summary>
        bool Connect(string portName, int baudRate = 115200);

        /// <summary>
        /// Ngắt kết nối khỏi robot.
        /// </summary>
        void Disconnect();

        /// <summary>
        /// Thực hiện Homing (G28).
        /// </summary>
        bool Home();

        /// <summary>
        /// Di chuyển tuyến tính đến một tọa độ tuyệt đối (G01).
        /// </summary>
        /// <param name="x">Tọa độ X (mm).</param>
        /// <param name="y">Tọa độ Y (mm).</param>
        /// <param name="z">Tọa độ Z (mm).</param>
        /// <param name="speedMmPerSec">Tốc độ (mm/s). Nếu null, dùng tốc độ hiện tại.</param>
        /// <returns>True nếu gửi lệnh thành công.</returns>
        bool MoveTo(double x, double y, double z, double? speedMmPerSec = null);

        /// <summary>
        /// Gửi một lệnh di chuyển (G01) mà không chờ hoàn thành.
        /// Được thiết kế để gọi liên tục trong một vòng lặp tracking.
        /// </summary>
        bool StreamMove(double x, double y, double z, double? speedMmPerSec = null);

        /// <summary>
        /// Điều khiển đầu kẹp (Gripper/Vacuum).
        /// </summary>
        /// <param name="on">True = Bật (M03), False = Tắt (M05).</param>
        /// <param name="value">Giá trị (ví dụ: góc cho gripper 0-100)[cite: 389].</param>
        bool SetGripper(bool on, int? value = null);

        /// <summary>
        /// Dừng (Dwell) trong một khoảng thời gian (G04).
        /// </summary>
        bool Wait(int milliseconds);

        /// <summary>
        /// Cài đặt gia tốc cho robot (M204).
        /// </summary>
        bool SetAcceleration(double accelMmPerSec2);

        /// <summary>
        /// Cài đặt "độ giật" (Jerk) - Tốc độ bắt đầu/kết thúc (M205).
        /// </summary>
        bool SetJerk(double jerkMmPerSec);

        /// <summary>
        /// Chọn loại đầu kẹp (M360).
        /// </summary>
        bool SetEndEffector(EndEffectorType effector);

        /// <summary>
        /// Gửi một lệnh G-Code tùy chỉnh và chờ "ok".
        /// </summary>
        bool SendCommand(string gcode);

        event EventHandler<string> Messaged;
    }
}
