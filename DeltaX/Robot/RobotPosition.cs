using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DeltaX.Robot
{
    /// <summary>
    /// Đại diện cho một tọa độ 3D (X, Y, Z) của robot.
    /// </summary>
    public struct RobotPosition
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }

        public RobotPosition(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public override string ToString()
        {
            return $"X:{X:F2}, Y:{Y:F2}, Z:{Z:F2}";
        }
    }

    /// <summary>
    /// Các loại đầu kẹp được hỗ trợ bởi robot.
    /// Dựa trên G-code M360 E<value>.
                /// </summary>
    public enum EndEffectorType
    {
        Vacuum = 0,  
        Gripper = 1, 
        Pen = 2,     
        Laser = 3,   
        Printer = 4, 
        Custom = 5   
    }
}
