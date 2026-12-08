using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LiteShot
{
    public partial class SnippingForm
    {
        [DllImport("winmm.dll")]
        private static extern uint timeBeginPeriod(uint uPeriod);

        [DllImport("winmm.dll")]
        private static extern uint timeEndPeriod(uint uPeriod);

        private Timer highFpsTimer;
        private Stopwatch animClock;
        private long lastTickMs;

        private Point targetGaussLoc;
        private bool hasGaussTarget = false;
        private PointF gaussPos, gaussVel;

        private Point targetColorLoc;
        private bool hasColorTarget = false;
        private PointF colorPos, colorVel;

        private PointF sizePos, sizeVel;

        private Point targetTopLoc;
        private Point hiddenTopLoc;
        private bool topModeShown = true;
        private PointF topPos, topVel;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x02000000; // WS_EX_COMPOSITED
                return cp;
            }
        }

        private void InitHighFpsAnimation()
        {
            timeBeginPeriod(1);
            animClock = Stopwatch.StartNew();
            lastTickMs = 0;

            targetTopLoc = topModeToolbar.Location;
            hiddenTopLoc = new Point(targetTopLoc.X, targetTopLoc.Y - 68);
            topModeToolbar.Location = hiddenTopLoc;
            topPos = hiddenTopLoc;
            topModeShown = true;

            highFpsTimer = new Timer { Interval = 4 };
            highFpsTimer.Tick += (s, e) =>
            {
                long now = animClock.ElapsedMilliseconds;
                float dt = Math.Min(0.03f, (now - lastTickMs) / 1000f);
                lastTickMs = now;
                if (dt <= 0) return;

                bool needFormInvalidate = false;

                if (dimAlpha < 135f)
                {
                    dimAlpha = Math.Min(135f, dimAlpha + 1000f * dt);
                    needFormInvalidate = true;
                }

                // Пружинная анимация верхней панели режимов (при старте и по ПКМ)
                if (topModeToolbar.Visible)
                {
                    Point topGoal = topModeShown ? targetTopLoc : hiddenTopLoc;
                    SpringSlide(topModeToolbar, ref topPos, ref topVel, topGoal, dt);
                    if (!topModeShown && topModeToolbar.Top <= hiddenTopLoc.Y + 2)
                        topModeToolbar.Visible = false;
                }

                if (gaussToolbar.Visible && hasGaussTarget)
                    SpringSlide(gaussToolbar, ref gaussPos, ref gaussVel, targetGaussLoc, dt);
                else
                    gaussPos = gaussToolbar.Location;

                if (sizeToolbar.Visible && hasSizeTarget)
                    SpringSlide(sizeToolbar, ref sizePos, ref sizeVel, targetSizeLoc, dt);
                else
                    sizePos = sizeToolbar.Location;

                if (colorToolbar.Visible && hasColorTarget)
                    SpringSlide(colorToolbar, ref colorPos, ref colorVel, targetColorLoc, dt);
                else
                    colorPos = colorToolbar.Location;

                if (needFormInvalidate)
                    this.Invalidate();
            };
            highFpsTimer.Start();
        }

        private void SetTopToolbarAnimated(bool show)
        {
            topModeShown = show;
            if (show)
            {
                if (!topModeToolbar.Visible)
                {
                    topModeToolbar.Location = hiddenTopLoc;
                    topPos = hiddenTopLoc;
                    topVel = PointF.Empty;
                    topModeToolbar.Visible = true;
                }
                topModeToolbar.BringToFront();
            }
        }

        private void SpringSlide(Control ctrl, ref PointF pos, ref PointF vel, Point target, float dt)
        {
            if (pos.IsEmpty && (ctrl.Left != 0 || ctrl.Top != 0))
                pos = new PointF(ctrl.Left, ctrl.Top);

            float stiffness = 420f;
            float damping = 23f;

            float dx = target.X - pos.X;
            float dy = target.Y - pos.Y;

            if (Math.Abs(dx) < 0.2f && Math.Abs(dy) < 0.2f && Math.Abs(vel.X) < 1f && Math.Abs(vel.Y) < 1f)
            {
                pos = new PointF(target.X, target.Y);
                vel = PointF.Empty;
                ctrl.Location = target;
                return;
            }

            float ax = dx * stiffness - vel.X * damping;
            float ay = dy * stiffness - vel.Y * damping;

            vel.X += ax * dt;
            vel.Y += ay * dt;

            pos.X += vel.X * dt;
            pos.Y += vel.Y * dt;

            ctrl.Location = new Point((int)Math.Round(pos.X), (int)Math.Round(pos.Y));
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timeEndPeriod(1);
            base.OnFormClosed(e);
        }
    }
}