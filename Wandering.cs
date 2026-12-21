using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace Your_Maid
{
    internal sealed partial class PetWindow
    {
        private readonly DispatcherTimer roam = new DispatcherTimer();
        private readonly Random random = new Random();
        private bool strolling;
        private int clearance = 180;
        private int stepsLeft;

        private void ConfigureWandering()
        {
            var menu = pet.ContextMenu;
            var toggle = new MenuItem { IsCheckable = true, IsChecked = true };
            toggle.Tag = "Walk";
            var distance = new MenuItem();
            distance.Tag = "Distance";
            foreach (int pixels in new[] { 100, 180, 300, 450 })
            {
                var item = new MenuItem { Header = pixels + " px", IsCheckable = true, IsChecked = pixels == clearance };
                item.Click += (s, e) =>
                {
                    clearance = pixels;
                    foreach (MenuItem option in distance.Items) option.IsChecked = option == item;
                };
                distance.Items.Add(item);
            }
            menu.Items.Insert(0, toggle);
            menu.Items.Insert(1, distance);
            menu.Items.Insert(2, new Separator());
            L10n.UpdateMenu(menu);
            menu.Opened += (s, e) => { L10n.UpdateMenu(menu); PauseWalk(); };
            toggle.Click += (s, e) =>
            {
                PauseWalk();
                roam.IsEnabled = toggle.IsChecked;
            };
            roam.Tick += (s, e) => WalkStep();
            Loaded += (s, e) => { PauseWalk(); roam.Start(); };
        }

        private void PauseWalk()
        {
            roam.Interval = TimeSpan.FromSeconds(random.Next(8, 17));
            if (!strolling) return;
            strolling = false;
            direction = 0;
            facing.ScaleX = 1;
            frameIndex = 0;
            ShowNextFrame();
        }

        internal static double CursorDistance(Rect box, Point cursor)
        {
            double x = Math.Max(0, Math.Max(box.Left - cursor.X, cursor.X - box.Right));
            double y = Math.Max(0, Math.Max(box.Top - cursor.Y, cursor.Y - box.Bottom));
            return Math.Sqrt(x * x + y * y);
        }

        internal static bool SafeStep(Rect box, Rect next, Point cursor, int pixels)
        {
            // Include rounding at fractional display scales. Never walk across the pointer.
            var path = Rect.Union(box, next);
            if (CursorDistance(path, cursor) >= pixels + 1) return true;
            return !path.Contains(cursor) && CursorDistance(next, cursor) > CursorDistance(box, cursor);
        }

        private void WalkStep()
        {
            if (sleeping || press.HasValue || dragging || pet.IsMouseOver || bubble.IsOpen || pet.ContextMenu.IsOpen ||
                (chat != null && chat.WindowState != WindowState.Minimized))
            {
                PauseWalk();
                return;
            }

            var area = Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle).WorkingArea;
            var scale = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice;
            var mouse = Forms.Cursor.Position;
            var cursor = new Point(mouse.X, mouse.Y);
            var box = Rect.Transform(new Rect(Left, Top, ActualWidth, ActualHeight), scale);
            double gap = CursorDistance(box, cursor);
            if (!strolling)
            {
                direction = gap < clearance + 80 ? (cursor.X < box.Left + box.Width / 2 ? 1 : -1)
                    : (random.Next(2) == 0 ? -1 : 1);
                if ((direction < 0 && box.Left < area.Left + 80) ||
                    (direction > 0 && box.Right > area.Right - 80)) direction = -direction;
                stepsLeft = random.Next(55, 135);
                strolling = true;
                facing.ScaleX = direction;
                frameIndex = 0;
                roam.Interval = TimeSpan.FromMilliseconds(40);
                ShowNextFrame();
            }
            var next = box;
            next.Offset(direction * 2.4 * scale.M11,
                Math.Max(-2, Math.Min(2, area.Bottom - 6 - box.Bottom)));
            if (next.Left < area.Left || next.Right > area.Right || next.Top < area.Top ||
                next.Bottom > area.Bottom || !SafeStep(box, next, cursor, clearance))
            {
                PauseWalk();
                return;
            }
            Left = next.Left / scale.M11;
            Top = next.Top / scale.M22;
            if (--stepsLeft == 0) PauseWalk();
        }
    }
}
