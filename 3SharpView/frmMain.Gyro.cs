using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace _3SharpView
{
    public partial class frmMain
    {
        private readonly GyroSteering steering = new GyroSteering();
        private volatile bool gyroMissing;
        private HandleView handleNormal, handleOverlay;
        private Label lblGyro;

        private void initGyro()
        {
            Image image;
            try
            {
                image = Image.FromFile(Path.Combine(AppContext.BaseDirectory, "assets", "overlay", "handle.png"));
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException)
            {
                return; // without the image the rest of the viewer still works
            }

            SizeF scale = new SizeF(CurrentAutoScaleDimensions.Width / 7F, CurrentAutoScaleDimensions.Height / 15F);
            Func<int, int, int, int, Rectangle> area = (x, y, w, h) => new Rectangle(
                (int)(x * scale.Width), (int)(y * scale.Height), (int)(w * scale.Width), (int)(h * scale.Height));

            handleNormal = new HandleView(image) { Bounds = area(752, 120, 68, 68), Visible = false };
            lblGyro = new Label { AutoSize = true, Location = area(752, 190, 0, 0).Location, Text = "Gyro: -" };

            ComboBox cbAxis = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Bounds = area(588, 290, 70, 23) };
            cbAxis.Items.AddRange(new object[] { GyroAxis.Roll, GyroAxis.Pitch, GyroAxis.Yaw });
            cbAxis.SelectedItem = steering.Axis;
            cbAxis.SelectedIndexChanged += (s, e) => steering.Axis = (GyroAxis)cbAxis.SelectedItem;
            CheckBox chkInvert = new CheckBox { Text = "Invert", Bounds = area(668, 290, 70, 23) };
            chkInvert.CheckedChanged += (s, e) => steering.Invert = chkInvert.Checked;
            Button btnCenter = new Button { Text = "Center", Bounds = area(744, 290, 75, 23) };
            btnCenter.Click += (s, e) => steering.Center();

            Control[] added = { handleNormal, lblGyro, cbAxis, chkInvert, btnCenter };
            Controls.AddRange(added);
            foreach (Control control in added) control.BringToFront();

            if (pnlOverlay != null)
            {
                handleOverlay = new HandleView(image) { Bounds = area(128, 55, 64, 64), Visible = false };
                addOverlayControl(handleOverlay);
                handleOverlay.BringToFront();
                // Visible button next to Connect, so no need to leave overlay mode.
                Button btnOverlayCenter = new Button
                {
                    Name = "btnOverlayCenter", Text = "Center", Bounds = area(262, 17, 66, 23),
                    UseVisualStyleBackColor = true,
                };
                btnOverlayCenter.Click += (s, e) => steering.Center();
                pnlOverlay.Controls.Add(btnOverlayCenter); // no drag handler, it must click
                pnlOverlay.ContextMenuStrip.Items.Insert(0,
                    new ToolStripMenuItem("Center handle", null, (s, e) => steering.Center()));
            }

            Timer timer = new Timer { Interval = 16 };
            timer.Tick += (s, e) =>
            {
                float angle = (float)steering.Angle;
                bool visible = steering.Visible;
                handleNormal.Angle = angle;
                handleNormal.Visible = visible;
                if (handleOverlay != null)
                {
                    handleOverlay.Angle = angle;
                    handleOverlay.Visible = visible;
                }
                lblGyro.Text = gyroMissing ? "Update 3input"
                    : visible ? "Gyro: " + angle.ToString("0") : "D-Up: show";
            };
            timer.Start();
        }
    }

    // Draws an image rotated around its center.
    class HandleView : Control
    {
        private readonly Image image;
        private float angle;

        public HandleView(Image image)
        {
            this.image = image;
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint
                | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            BackColor = Color.Transparent;
        }

        public float Angle
        {
            get { return angle; }
            set
            {
                if (Math.Abs(angle - value) < 0.5f) return;
                angle = value;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            // Leave room so the corners are not clipped while turning.
            float side = Math.Min(Width, Height) / 1.15f;
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            e.Graphics.TranslateTransform(Width / 2f, Height / 2f);
            e.Graphics.RotateTransform(angle);
            e.Graphics.DrawImage(image, -side / 2, -side / 2, side, side);
        }
    }
}
