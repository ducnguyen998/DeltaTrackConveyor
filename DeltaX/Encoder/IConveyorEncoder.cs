using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DeltaX.Encoder
{
    /// <summary>
    /// Giao diện chuẩn hóa cho bất kỳ bộ đọc Encoder băng tải nào.
    /// Định nghĩa các chức năng cốt lõi để khởi tạo, đọc giá trị
    /// và quản lý kết nối.
    /// </summary>
    public interface IConveyorEncoder
    {
        /// <summary>
        /// Trạng thái kết nối hiện tại của Encoder.
        /// (true = Đã kết nối, false = Mất kết nối)
        /// </summary>
        bool IsConnected { get; }

        /// <summary>
        /// Giá trị xung (pulse) thô hiện tại của Encoder.
        /// Đây là giá trị cốt lõi cho mọi tính toán tracking.
        /// </summary>
        long CurrentPulseValue { get; }

        /// <summary>
        /// (Tùy chọn) Tốc độ hiện tại tính bằng xung trên giây (Pulses per Second).
        /// Hữu ích cho việc hiển thị trên UI.
        /// </summary>
        double SpeedPulsesPerSecond { get; }

        /// <summary>
        /// Sự kiện được kích hoạt khi trạng thái kết nối thay đổi.
        /// Dùng để cập nhật UI hoặc xử lý lỗi.
        /// </summary>
        event Action<bool> ConnectionStatusChanged;

        /// <summary>
        /// Sự kiện được kích hoạt khi có lỗi xảy ra.
        /// </summary>
        event Action<string> ErrorOccurred;

        /// <summary>
        /// Khởi tạo và mở kết nối đến phần cứng Encoder (hoặc bộ giả lập).
        /// </summary>
        /// <returns>True nếu kết nối thành công, ngược lại là false.</returns>
        bool Connect();

        /// <summary>
        /// Đóng kết nối đến phần cứng Encoder.
        /// </summary>
        void Disconnect();

        /// <summary>
        /// Đặt lại (Reset) giá trị xung của Encoder về 0.
        /// Thường dùng khi bắt đầu ca làm việc hoặc sau khi bảo trì.
        /// </summary>
        void ResetCounter();
    }
}
