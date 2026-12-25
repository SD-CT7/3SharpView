using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace _3SharpView
{
    // Compact, borderless chroma-key view. Kept apart from the original layout,
    // which stays intact and can be restored at any time.
    public partial class frmMain
    {
        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HT_CAPTION = 0x2;
        private const double CirclePadTravel = 1 / 5.0;

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        private Panel pnlOverlay;
        private OverlayButton[] overlayButtons;
        private PictureBox ovCirclePad;
        private Point ovCirclePadHome;
        private SizeF ovScale;
        private Size normalClientSize;
        private Color lblIpColor;
        private Point lblIpHome, txtIpHome, btnConnHome;
        private bool overlayActive;

        private sealed class OverlayButton
        {
            public uint Bit;
            public PictureBox Box;
            public Image Normal;
            public Image Pushed;
        }

        private void initOverlay()
        {
            ToolStripMenuItem viewMenu = new ToolStripMenuItem("&View");
            ToolStripMenuItem overlayItem = new ToolStripMenuItem("&Overlay mode", null, (s, e) => setOverlay(true));
            viewMenu.DropDownItems.Add(overlayItem);
            mnuTop.Items.Insert(1, viewMenu);

            try
            {
                buildOverlay();
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException)
            {
                // Missing or broken images only disable the overlay; the normal view still works.
                pnlOverlay?.Dispose();
                pnlOverlay = null;
                overlayItem.Enabled = false;
                overlayItem.ToolTipText = ex.Message;
            }
        }

        private void buildOverlay()
        {
            btns map = new btns();
            pnlOverlay = new Panel { Dock = DockStyle.Fill, BackColor = Color.Lime, Visible = false };

            overlayButtons = new[]
            {
                addOverlayButton(map.a, "A", 250, 130, 30, 30),
                addOverlayButton(map.b, "B", 220, 160, 30, 30),
                addOverlayButton(map.x, "X", 220, 100, 30, 30),
                addOverlayButton(map.y, "Y", 190, 130, 30, 30),
                addOverlayButton(map.l, "L", 45, 60, 80, 25),
                addOverlayButton(map.r, "R", 195, 60, 80, 25),
            };

            // Added before the frame so that the pad is drawn on top of it.
            ovCirclePad = new OvalPictureBox
            {
                BackColor = Color.Transparent,
                Image = loadOverlayImage("CP.png"),
                SizeMode = PictureBoxSizeMode.StretchImage,
            };
            ovCirclePad.Bounds = new Rectangle(60, 130, 50, 50);
            addOverlayControl(ovCirclePad);

            addOverlayControl(new PictureBox
            {
                Image = loadOverlayImage("CP_flame.png"),
                SizeMode = PictureBoxSizeMode.StretchImage,
                Bounds = new Rectangle(45, 115, 80, 80),
            });

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("Back to normal view", null, (s, e) => setOverlay(false));
            menu.Items.Add("Exit", null, (s, e) => Application.Exit());
            pnlOverlay.ContextMenuStrip = menu;
            pnlOverlay.MouseDown += overlay_MouseDown;

            // Follow the DPI/font scaling that was already applied to the form.
            ovScale = new SizeF(CurrentAutoScaleDimensions.Width / 7F, CurrentAutoScaleDimensions.Height / 15F);
            pnlOverlay.Scale(ovScale);
            ovCirclePadHome = ovCirclePad.Location;

            Controls.Add(pnlOverlay);
        }

        private OverlayButton addOverlayButton(uint bit, string name, int x, int y, int width, int height)
        {
            OverlayButton button = new OverlayButton
            {
                Bit = bit,
                Normal = loadOverlayImage(name + ".png"),
                Pushed = loadOverlayImage(name + "_push.png"),
                Box = new PictureBox
                {
                    SizeMode = PictureBoxSizeMode.StretchImage,
                    Bounds = new Rectangle(x, y, width, height),
                },
            };
            button.Box.Image = button.Normal;
            addOverlayControl(button.Box);
            return button;
        }

        private void addOverlayControl(Control control)
        {
            control.MouseDown += overlay_MouseDown;
            pnlOverlay.Controls.Add(control);
        }

        private static Image loadOverlayImage(string fileName)
        {
            // Relative to the exe, not to the current working directory.
            return Image.FromFile(Path.Combine(AppContext.BaseDirectory, "assets", "overlay", fileName));
        }

        private void setOverlay(bool enable)
        {
            if (pnlOverlay == null || enable == overlayActive)
            {
                return;
            }
            overlayActive = enable;
            SuspendLayout();
            if (enable)
            {
                normalClientSize = ClientSize;
                lblIpHome = lblIP.Location;
                txtIpHome = txt3dsIp.Location;
                btnConnHome = btn3DsConn.Location;
                lblIpColor = lblIP.ForeColor;
                lblIP.ForeColor = Color.White;

                // The connection controls are shared by both views.
                pnlOverlay.Controls.AddRange(new Control[] { lblIP, txt3dsIp, btn3DsConn });
                lblIP.Location = scaled(20, 20);
                txt3dsIp.Location = scaled(70, 17);
                btn3DsConn.Location = scaled(180, 17);

                FormBorderStyle = FormBorderStyle.None;
                ClientSize = new Size(scaled(340, 240));
                pnlOverlay.Visible = true;
                pnlOverlay.BringToFront();
            }
            else
            {
                pnlOverlay.Visible = false;
                Controls.AddRange(new Control[] { lblIP, txt3dsIp, btn3DsConn });
                lblIP.Location = lblIpHome;
                lblIP.ForeColor = lblIpColor;
                txt3dsIp.Location = txtIpHome;
                btn3DsConn.Location = btnConnHome;
                lblIP.BringToFront();
                txt3dsIp.BringToFront();
                btn3DsConn.BringToFront();

                FormBorderStyle = FormBorderStyle.FixedSingle;
                ClientSize = normalClientSize;
            }
            ResumeLayout(true);
        }

        private Point scaled(int x, int y)
        {
            return new Point((int)(x * ovScale.Width), (int)(y * ovScale.Height));
        }

        // Called from the queue thread.
        private void updateOverlay(bool[] bits, inputs input)
        {
            if (pnlOverlay == null)
            {
                return;
            }
            BeginInvoke(new MethodInvoker(() =>
            {
                foreach (OverlayButton button in overlayButtons)
                {
                    Image image = bits[button.Bit] ? button.Pushed : button.Normal;
                    if (button.Box.Image != image)
                    {
                        button.Box.Image = image;
                    }
                }
                ovCirclePad.Location = new Point(
                    ovCirclePadHome.X + (int)(input.cp_x * CirclePadTravel * ovScale.Width),
                    ovCirclePadHome.Y - (int)(input.cp_y * CirclePadTravel * ovScale.Height));
            }));
        }

        private void overlay_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                // Let Windows treat the drag as a title bar drag.
                ReleaseCapture();
                SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HT_CAPTION, IntPtr.Zero);
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (overlayActive && keyData == Keys.Escape)
            {
                setOverlay(false);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
