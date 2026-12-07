using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace BackstageLoop.Ui
{
    public enum DotState { Off, On, Wait, Error }

    /// <summary>
    /// The 8 px status dot. "On" shows the orange dot with a soft ring that pulses (like the old CSS
    /// animation), but the pulse only runs while the window is actually on screen and is capped at
    /// 30 fps. Hidden or minimised, nothing animates, so the app gives Windows no frames to compose.
    /// </summary>
    public sealed class StatusDot : Grid
    {
        private readonly Ellipse ring = new Ellipse { Width = 20, Height = 20, IsHitTestVisible = false };
        private readonly Ellipse dot = new Ellipse { Width = 8, Height = 8 };
        private readonly ScaleTransform ringScale = new ScaleTransform(0.7, 0.7); // 14 px = 8 px dot + 3 px ring
        private DotState state = DotState.Off;
        private bool animationsAllowed;
        private bool pulsing;

        public StatusDot()
        {
            Width = 8;
            Height = 8;
            ring.RenderTransformOrigin = new Point(0.5, 0.5);
            ring.RenderTransform = ringScale;
            ring.SetResourceReference(Shape.FillProperty, "AccentSoftBrush");

            // A Canvas never clips, so the ring can spill outside the 8 px box like a CSS box-shadow.
            var holder = new Canvas { IsHitTestVisible = false };
            Canvas.SetLeft(ring, -6);
            Canvas.SetTop(ring, -6);
            holder.Children.Add(ring);
            Children.Add(holder);
            Children.Add(dot);
            Apply();
        }

        public DotState State
        {
            get => state;
            set { if (state != value) { state = value; Apply(); } }
        }

        public void SetAnimationsAllowed(bool allowed)
        {
            if (animationsAllowed == allowed) return;
            animationsAllowed = allowed;
            UpdatePulse();
        }

        private void Apply()
        {
            string brush = state switch
            {
                DotState.On => "AccentBrush",
                DotState.Wait => "WarnBrush",
                DotState.Error => "DangerBrush",
                _ => "Text3Brush"
            };
            dot.SetResourceReference(Shape.FillProperty, brush);
            ring.Visibility = state == DotState.On ? Visibility.Visible : Visibility.Collapsed;
            UpdatePulse();
        }

        private void UpdatePulse()
        {
            bool want = state == DotState.On && animationsAllowed;
            if (want == pulsing) return;
            pulsing = want;

            if (want)
            {
                // 0% / 100%: 3 px ring at full strength. 50%: 6 px ring, faded out. 1.8 s, ease-in-out.
                var ease = new SineEase { EasingMode = EasingMode.EaseInOut };
                var grow = new DoubleAnimation(0.7, 1.0, TimeSpan.FromSeconds(0.9))
                { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = ease };
                var fade = new DoubleAnimation(1.0, 0.0, TimeSpan.FromSeconds(0.9))
                { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = ease };
                Timeline.SetDesiredFrameRate(grow, 30);
                Timeline.SetDesiredFrameRate(fade, 30);
                ringScale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
                ringScale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
                ring.BeginAnimation(OpacityProperty, fade);
            }
            else
            {
                ringScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                ringScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                ring.BeginAnimation(OpacityProperty, null);
                ringScale.ScaleX = ringScale.ScaleY = 0.7;
                ring.Opacity = 1.0;
            }
        }
    }
}
