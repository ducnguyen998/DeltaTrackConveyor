using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DeltaX.Conveyor
{
    /// <summary>
    /// Các chế độ hoạt động của băng tải X Conveyor
    /// </summary>
    public enum ConveyorMode
    {
        /// <summary>
        /// [value] = 0: Dùng chân stepper như digital output. [cite: 15]
        /// </summary>
        Output = 0,

        /// <summary>
        /// [value] = 1: Điều khiển vị trí qua serial. [cite: 16]
        /// </summary>
        Position = 1,

        /// <summary>
        /// [value] = 2: Điều khiển tốc độ qua serial. [cite: 17]
        /// </summary>
        Velocity = 2,

        /// <summary>
        /// [value] = 3: Điều khiển tốc độ bằng nút bấm. [cite: 18]
        /// </summary>
        Manual = 3
    }
}
