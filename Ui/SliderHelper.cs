using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace BackstageLoop.Ui
{
    internal static class SliderHelper
    {
        /// <summary>
        /// Makes a WPF slider behave like the old HTML range input: pressing anywhere on the track
        /// jumps there (IsMoveToPointEnabled) and keeps dragging until the button is released.
        /// </summary>
        public static void EnableClickAndDrag(Slider slider)
        {
            slider.AddHandler(UIElement.PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler((_, e) =>
            {
                if (slider.Template?.FindName("PART_Track", slider) is not Track track) return;
                Thumb? thumb = track.Thumb;
                if (thumb == null || thumb.IsMouseOver) return;
                slider.UpdateLayout(); // the thumb has just moved under the pointer
                thumb.RaiseEvent(new MouseButtonEventArgs(e.MouseDevice, e.Timestamp, MouseButton.Left)
                {
                    RoutedEvent = UIElement.MouseLeftButtonDownEvent,
                    Source = thumb
                });
            }), true);
        }

        /// <summary>True while the user is dragging this slider (its thumb holds the mouse capture).</summary>
        public static bool IsDragging(Slider slider) => slider.IsMouseCaptureWithin;
    }
}
