using System;

namespace _3SharpView
{
    public enum GyroAxis { Roll, Pitch, Yaw }

    // Turns the gyroscope's angular rate into a steering wheel angle.
    // Thread safe: Add is called from the socket thread, the rest from the UI.
    public class GyroSteering
    {
        private const double UnitsPerDps = 14.375;
        private const double DeadZoneDps = 2.0; // hides sensor noise at rest
        private const double PacketHz = 60.0;
        private const int CalibrationSamples = 60;
        public const double MaxAngle = 180.0;

        private readonly object gate = new object();
        private GyroAxis axis = GyroAxis.Yaw;
        private bool invert;
        private double angle, bias, sum;
        private int samples, lastSeq = -1;

        public GyroAxis Axis
        {
            get { lock (gate) return axis; }
            set { lock (gate) { axis = value; Reset(); } }
        }

        public bool Invert
        {
            get { lock (gate) return invert; }
            set { lock (gate) { invert = value; angle = 0; } }
        }

        // Degrees, clockwise positive.
        public double Angle { get { lock (gate) return angle; } }

        public bool Calibrating { get { lock (gate) return samples < CalibrationSamples; } }

        // Centers the wheel and measures the zero offset again. Hold the 3DS still.
        public void Reset()
        {
            lock (gate)
            {
                angle = bias = sum = 0;
                samples = 0;
                lastSeq = -1;
            }
        }

        public void Add(inputs input)
        {
            if (!input.hasGyro) return;
            lock (gate)
            {
                int raw = axis == GyroAxis.Roll ? input.gyro_x
                        : axis == GyroAxis.Pitch ? input.gyro_y : input.gyro_z;
                // The frame counter gives the elapsed time even if TCP delivers in bursts.
                int frames = lastSeq < 0 ? 1 : (input.seq - lastSeq) & 0xFF;
                lastSeq = input.seq;

                if (samples < CalibrationSamples)
                {
                    sum += raw;
                    if (++samples == CalibrationSamples) bias = sum / samples;
                    return;
                }

                double dps = (raw - bias) / UnitsPerDps;
                // On real hardware, turning the wheel right gives a negative yaw rate.
                if (axis == GyroAxis.Yaw) dps = -dps;
                if (Math.Abs(dps) < DeadZoneDps) return;
                angle += (invert ? -dps : dps) * frames / PacketHz;
                angle = Math.Max(-MaxAngle, Math.Min(MaxAngle, angle));
            }
        }
    }
}
