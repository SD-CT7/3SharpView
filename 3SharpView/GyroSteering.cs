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
        private const int StillSamples = 60;       // about 1 s
        private const int StillSpread = 30;        // raw units the sensor may jitter at rest
        private const int StillMaxOffset = 150;    // larger values are real rotation
        public const double MaxAngle = 180.0;

        private const uint DRight = 1u << 4, DLeft = 1u << 5, DUp = 1u << 6, DDown = 1u << 7;

        private readonly object gate = new object();
        private GyroAxis axis = GyroAxis.Yaw;
        private bool invert, visible;
        private double angle, bias, sum;
        private int samples, min, max, lastSeq = -1;
        private uint lastButtons;

        public GyroAxis Axis
        {
            get { lock (gate) return axis; }
            set { lock (gate) { axis = value; angle = bias = 0; samples = 0; } }
        }

        public bool Invert
        {
            get { lock (gate) return invert; }
            set { lock (gate) { invert = value; angle = 0; } }
        }

        // D-Pad Up shows the wheel, any other D-Pad direction hides it.
        public bool Visible { get { lock (gate) return visible; } }

        // Degrees, clockwise positive.
        public double Angle { get { lock (gate) return angle; } }

        // Makes the current direction the new zero.
        public void Center()
        {
            lock (gate) angle = 0;
        }

        // For a new connection.
        public void Reset()
        {
            lock (gate)
            {
                angle = bias = 0;
                samples = 0;
                lastSeq = -1;
                lastButtons = 0;
                visible = false;
            }
        }

        public void Add(inputs input)
        {
            lock (gate)
            {
                uint pressed = input.btn & ~lastButtons;
                lastButtons = input.btn;
                bool show = (pressed & DUp) != 0;
                if (show) visible = true;
                else if ((pressed & (DDown | DLeft | DRight)) != 0) visible = false;

                if (!input.hasGyro) return;
                int raw = axis == GyroAxis.Roll ? input.gyro_x
                        : axis == GyroAxis.Pitch ? input.gyro_y : input.gyro_z;
                // The frame counter gives the elapsed time even if TCP delivers in bursts.
                int frames = lastSeq < 0 ? 1 : (input.seq - lastSeq) & 0xFF;
                lastSeq = input.seq;
                MeasureBias(raw);

                if (show)
                {
                    angle = 0; // the direction in this frame is the zero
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

        // The sensor reports a small offset at rest. Measure it in the background
        // whenever the 3DS stays still, so nobody has to wait for it.
        private void MeasureBias(int raw)
        {
            if (samples == 0) { min = max = raw; sum = 0; }
            min = Math.Min(min, raw);
            max = Math.Max(max, raw);
            sum += raw;
            samples++;
            if (max - min > StillSpread || Math.Abs(raw) > StillMaxOffset)
            {
                samples = 0;
            }
            else if (samples == StillSamples)
            {
                bias = sum / samples;
                samples = 0;
            }
        }
    }
}
