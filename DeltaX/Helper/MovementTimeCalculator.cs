using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DeltaX.Helper
{
    /// <summary>
    /// Tương đương với SmoothStepOrder 
    /// </summary>
    public enum SmoothStepOrder : byte
    {
        Linear = 0,    // matches SmoothStep(x) = x
        Cubic = 1,     // SmoothStep(x) = x^2 * (3 - 2x)
        Quintic = 2,
        Septic = 3,
        Nonic = 4
    }

    /// <summary>
    /// Tương đương với MovementConstraints 
    /// </summary>
    public class MovementConstraints
    {
        public double MaxVelocity = MovementTimeCalculator.DefaultMaxVelocity;
        public double MaxAcceleration = MovementTimeCalculator.DefaultMaxAcceleration;
        public double InterruptCycleMin = MovementTimeCalculator.DefaultInterruptCycleMin;
        public double MicrosecondsPerSecond = MovementTimeCalculator.MicrosecondsPerSecond;
    }

    /// <summary>
    /// Tương đương với MovementRequest 
    /// </summary>
    public class MovementRequest
    {
        public double StartVelocity = 0.0;
        public double CommandedVelocity = 0.0;
        public double EndVelocity = 0.0;
        public double Acceleration = 0.0;
        public double Distance = 0.0;
        public SmoothStepOrder SmoothStepOrder = SmoothStepOrder.Cubic;
    }

    /// <summary>
    /// Lớp tĩnh chứa logic tính toán thời gian di chuyển.
    /// </summary>
    public static class MovementTimeCalculator
    {
        // --- Hằng số ---
        public const double DefaultInterruptCycleMin = 150.0;    // microseconds
        public const double MicrosecondsPerSecond = 1_000_000.0;
        public const double DefaultTimeToNumInterrupt = MicrosecondsPerSecond / DefaultInterruptCycleMin;
        public const double DefaultMaxVelocity = 900.0;          // mm/s
        public const double DefaultMaxAcceleration = 30000.0;    // mm/s^2

        // --- Phương thức Public ---

        /// <summary>
        /// Tính toán tổng thời gian di chuyển (tính bằng giây).
        /// </summary>
        public static double CalculateMovementTime(in MovementRequest request)
        {
            // Cung cấp một overload để tạo MovementConstraints mặc định
            return CalculateMovementTime(request, new MovementConstraints());
        }

        public static double CalculateMovementTime(in MovementRequest request, in MovementConstraints constraints)
        {
            // Q_UNUSED(request.endVelocity); // Không cần thiết trong C#

            if (request.Distance <= 0.0)
            {
                return 0.0;
            }

            double maxVelocityLimit = ClampPositive(constraints.MaxVelocity, DefaultMaxVelocity);
            double velocity = Clamp(request.CommandedVelocity, 0.0, maxVelocityLimit);
            if (velocity <= 0.0)
            {
                return 0.0;
            }

            double interruptCycleMin = ClampPositive(constraints.InterruptCycleMin, DefaultInterruptCycleMin);
            double microsecondsPerSecond = ClampPositive(constraints.MicrosecondsPerSecond, MicrosecondsPerSecond);
            double timeToNumInterrupt = microsecondsPerSecond / interruptCycleMin;

            double maxAccelerationLimit = ClampPositive(constraints.MaxAcceleration, DefaultMaxAcceleration);
            double acceleration = Clamp(request.Acceleration, 0.0, maxAccelerationLimit);
            if (acceleration < 1e-6)
            {
                acceleration = 1e-6;
            }

            double beginEndVelocity = request.StartVelocity;
            if (beginEndVelocity < 0.0)
            {
                beginEndVelocity = 0.0;
            }
            if (beginEndVelocity > velocity)
            {
                beginEndVelocity = velocity;
            }
            if (beginEndVelocity < 1e-6)
            {
                beginEndVelocity = 1e-6;
            }

            double beginEndIntCycle = velocity * interruptCycleMin / beginEndVelocity;
            if (beginEndIntCycle < interruptCycleMin)
            {
                beginEndIntCycle = interruptCycleMin;
            }

            double timeUsForChangeVelocity = 0.0;
            double fIncrease = 0.0;
            if (beginEndIntCycle > interruptCycleMin && velocity > beginEndVelocity)
            {
                timeUsForChangeVelocity = (velocity - beginEndVelocity) / acceleration * microsecondsPerSecond;
                if (timeUsForChangeVelocity < 0.0)
                {
                    timeUsForChangeVelocity = 0.0;
                }
                fIncrease = beginEndIntCycle - interruptCycleMin;
            }

            double timeMove = request.Distance / velocity;
            long totalInterrupts = (long)Math.Round(timeMove * timeToNumInterrupt);
            if (totalInterrupts <= 0)
            {
                totalInterrupts = 1;
            }

            long accelUntil = totalInterrupts / 2;

            double currentCycle = beginEndIntCycle;
            double timeCounter = 0.0;
            double totalTimeUs = 0.0;
            long interruptCounterWhenAccel = 0;

            for (long totalCounter = 1; totalCounter <= totalInterrupts; ++totalCounter)
            {
                double elapsed = currentCycle;
                totalTimeUs += elapsed;

                if (timeUsForChangeVelocity > 0.0 && fIncrease > 0.0)
                {
                    if (totalCounter <= accelUntil && currentCycle > interruptCycleMin)
                    {
                        timeCounter += elapsed;
                        if (timeCounter > timeUsForChangeVelocity)
                        {
                            timeCounter = timeUsForChangeVelocity;
                        }
                        double ratio = Clamp01(timeUsForChangeVelocity > 0.0
                                                 ? timeCounter / timeUsForChangeVelocity
                                                 : 0.0);
                        currentCycle = beginEndIntCycle - SmoothStep(ratio, request.SmoothStepOrder) * fIncrease;
                        if (currentCycle < interruptCycleMin)
                        {
                            currentCycle = interruptCycleMin;
                        }
                        interruptCounterWhenAccel = totalCounter;
                    }
                    else if (interruptCounterWhenAccel > 0 &&
                             totalCounter >= (totalInterrupts - interruptCounterWhenAccel - 2) &&
                             currentCycle < beginEndIntCycle)
                    {
                        timeCounter -= elapsed;
                        if (timeCounter < 0.0)
                        {
                            timeCounter = 0.0;
                        }
                        double ratio = Clamp01(timeUsForChangeVelocity > 0.0
                                                 ? timeCounter / timeUsForChangeVelocity
                                                 : 0.0);
                        currentCycle = beginEndIntCycle - SmoothStep(ratio, request.SmoothStepOrder) * fIncrease;
                        if (currentCycle > beginEndIntCycle)
                        {
                            currentCycle = beginEndIntCycle;
                        }
                    }
                }
            }

            return totalTimeUs / microsecondsPerSecond;
        }

        // --- Phương thức Private (Helpers) ---

        /// <summary>
        /// Kẹp một giá trị trong khoảng [0.0, 1.0].
        /// </summary>
        private static double Clamp01(double value)
        {
            return Clamp(value, 0.0, 1.0);
        }

        /// <summary>
        /// Áp dụng hàm smoothstep cho giá trị đã được kẹp [0, 1].
        /// </summary>
        private static double SmoothStep(double x, SmoothStepOrder order)
        {
            double clamped = Clamp01(x); // Đảm bảo giá trị nằm trong [0, 1]
            switch (order)
            {
                case SmoothStepOrder.Linear:
                    return clamped;
                case SmoothStepOrder.Quintic:
                    {
                        double x2 = clamped * clamped;
                        double x3 = x2 * clamped;
                        return x3 * (10.0 + clamped * (6.0 * clamped - 15.0));
                    }
                case SmoothStepOrder.Septic:
                    {
                        double x2 = clamped * clamped;
                        double x4 = x2 * x2;
                        return x4 * (35.0 + clamped * (clamped * (70.0 - 20.0 * clamped) - 84.0));
                    }
                case SmoothStepOrder.Nonic:
                    {
                        double x2 = clamped * clamped;
                        double x4 = x2 * x2;
                        double x5 = x4 * clamped;
                        return x5 * (126.0 + clamped * (clamped * (540.0 + clamped * (70.0 * clamped - 315.0)) - 420.0));
                    }
                case SmoothStepOrder.Cubic:
                default:
                    {
                        double x2 = clamped * clamped;
                        return x2 * (3.0 - 2.0 * clamped);
                    }
            }
        }

        /// <summary>
        /// Đảm bảo giá trị là dương, nếu không thì trả về giá trị dự phòng.
        /// </summary>
        private static double ClampPositive(double value, double fallback)
        {
            return value > 0.0 ? value : fallback;
        }

        // Replace all instances of Math.Clamp with a custom Clamp implementation
        private static double Clamp(double value, double min, double max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
