using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DeltaX.Conveyor
{
    /// <summary>
    /// Giao diện chuẩn hóa cho băng tải (Conveyor).
    /// Hoạt động với đơn vị mm và mm/s.
    /// </summary>
    public interface IConveyor
    {
        /// <summary>
        /// Trạng thái kết nối.
        /// </summary>
        bool IsConnected { get; }

        /// <summary>
        /// Vị trí hiện tại của băng tải (đơn vị: mm).
        /// </summary>
        double CurrentPositionMm { get; }

        /// <summary>
        /// Tốc độ hiện tại của băng tải (đơn vị: mm/s).
        /// Giá trị này được tính toán dựa trên sự thay đổi vị trí.
        /// </summary>
        double CurrentSpeedMmPerSecond { get; }

        /// <summary>
        /// Chế độ hoạt động hiện tại (Position, Velocity, etc.).
        /// </summary>
        ConveyorMode CurrentMode { get; }

        /// <summary>
        /// Sự kiện kích hoạt khi trạng thái kết nối thay đổi.
        /// </summary>
        event Action<bool> ConnectionStatusChanged;

        /// <summary>
        /// Sự kiện kích hoạt khi có lỗi.
        /// </summary>
        event Action<string> ErrorOccurred;

        /// <summary>
        /// Sự kiện kích hoạt khi vị trí được cập nhật (từ luồng polling).
        /// </summary>
        event Action<double> PositionUpdated;

        /// <summary>
        /// Kết nối đến băng tải qua cổng COM.
        /// </summary>
        bool Connect(string portName, int baudRate = 115200);

        /// <summary>
        /// Ngắt kết nối khỏi băng tải.
        /// </summary>
        void Disconnect();

        /// <summary>
        /// Đặt lại vị trí hiện tại của encoder về 0.
        /// </summary>
        /// <returns>True nếu thành công.</returns>
        bool ResetPosition();

        /// <summary>
        /// Thay đổi chế độ hoạt động của băng tải.
        /// </summary>
        /// <returns>True nếu thành công.</returns>
        bool SetMode(ConveyorMode mode);

        /// <summary>
        /// Khởi động băng tải chạy ở chế độ Velocity.
        /// </summary>
        /// <param name="speedMmPerSecond">Tốc độ (mm/s). Giá trị âm để chạy ngược.</param>
        /// <returns>True nếu thành công.</returns>
        bool Start(double speedMmPerSecond);

        /// <summary>
        /// Dừng băng tải (bằng cách set tốc độ về 0).
        /// </summary>
        /// <returns>True nếu thành công.</returns>
        bool Stop();

        /// <summary>
        /// Di chuyển băng tải đến một vị trí tuyệt đối (ở chế độ Position).
        /// </summary>
        /// <param name="positionMm">Vị trí đích (mm).</param>
        /// <param name="speedMmPerSecond">Tốc độ di chuyển (mm/s).</param>
        /// <returns>True nếu thành công.</returns>
        bool MoveToPosition(double positionMm, double speedMmPerSecond);

        event EventHandler<string> Messaged;
    }
}
