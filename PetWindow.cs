using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Screen = System.Windows.Forms.Screen;

namespace Your_Maid
{
    internal sealed partial class PetWindow : Window
    {
        private readonly Image pet = new Image { Cursor = Cursors.Hand };
        private readonly DispatcherTimer timer = new DispatcherTimer();
        private readonly GifBitmapDecoder idle;
        private readonly BitmapSource[] walk = new BitmapSource[4];
        private readonly BitmapSource[] rest = new BitmapSource[15];
        private bool sleeping = true;
        private bool peeking;
        private readonly ScaleTransform facing = new ScaleTransform();
        private bool dragging;
        private int direction;
        private double turnAnchor;
        private int frameIndex;
        private Point? press;
        private bool doubleClick;
        private ChatWindow chat;
        private readonly InferenceEngine engine = new InferenceEngine();
        private readonly TextBlock greetingText = new TextBlock
        {
            FontSize = 15, FontFamily = new FontFamily("Microsoft YaHei UI"), Foreground = Brushes.Maroon
        };
        private readonly Popup bubble = new Popup();
        private readonly BitmapImage greeting = new BitmapImage(new Uri("pack://application:,,,/Your-Maid;component/Assets/Greet.png"));

        [STAThread]
        public static void Main()
        {
            // Keep the handle alive across startup recovery and the entire WPF message loop.
            using (var instance = new System.Threading.Mutex(false, @"Local\Your-Maid.Desktop", out bool first))
            {
                if (!first || Updates.UpdateLaunch.RecoverBeforeStartup()) return;
                RunApplication();
            }
        }

        private static void RunApplication()
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            L10n.Refresh();
            Updates.UpdateWindow.Schedule();
            var window = new PetWindow();
            Updates.UpdateLaunch.ConfirmStartup(window);
            app.Run(window);
        }

        public PetWindow()
        {
            Title = "Your-Maid";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            Width = Height = Preferences.PetSide;
            RenderOptions.SetBitmapScalingMode(pet, BitmapScalingMode.HighQuality);
            Left = SystemParameters.WorkArea.Right - Width - 24;
            Top = SystemParameters.WorkArea.Bottom - Height - 16;
            Content = pet;
            var panel = new StackPanel();
            panel.Children.Add(new Border
            {
                Background = Brushes.LavenderBlush, BorderBrush = Brushes.PaleVioletRed,
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(15),
                Padding = new Thickness(12, 8, 12, 8),
                Child = greetingText
            });
            panel.Children.Add(new System.Windows.Shapes.Polygon
            {
                Points = PointCollection.Parse("0,0 16,0 8,9"), Fill = Brushes.PaleVioletRed,
                HorizontalAlignment = HorizontalAlignment.Center
            });
            bubble.Child = panel;
            bubble.PlacementTarget = pet;
            bubble.Placement = PlacementMode.Top;
            bubble.AllowsTransparency = true;
            bubble.IsHitTestVisible = false;
            pet.MouseEnter += (s, e) => { PauseWalk(); CheckHead(e.GetPosition(this)); };
            pet.MouseLeave += (s, e) => SetGreeting(false);
            pet.RenderTransformOrigin = new Point(0.5, 0.5);
            pet.RenderTransform = facing;
            for (int i = 0; i < rest.Length; i++)
                using (var stream = typeof(PetWindow).Assembly.GetManifestResourceStream($"Rest.Frame{i:D2}.png"))
                    rest[i] = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            engine.Changed += UpdateRest;
            using (var stream = typeof(PetWindow).Assembly.GetManifestResourceStream("Walk.png"))
            {
                var sheet = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                for (int i = 0; i < walk.Length; i++)
                {
                    walk[i] = new CroppedBitmap(sheet, new Int32Rect(i % 2 * 256, i / 2 * 256, 256, 256));
                    walk[i].Freeze();
                }
            }

            using (var stream = typeof(PetWindow).Assembly.GetManifestResourceStream("Idle.gif"))
                idle = new GifBitmapDecoder(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);

            timer.Tick += (s, e) => ShowNextFrame();
            Loaded += (s, e) => { ShowNextFrame(); timer.Start(); };
            Closed += (s, e) =>
            {
                engine.Changed -= UpdateRest;
                bubble.IsOpen = false;
                timer.Stop();
                roam.Stop();
                engine.Dispose();
            };

            pet.MouseLeftButtonDown += (s, e) =>
            {
                PauseWalk();
                if (!pet.CaptureMouse()) return;
                doubleClick = e.ClickCount == 2;
                press = e.GetPosition(this);
                turnAnchor = Left;
            };
            pet.MouseMove += OnPetMove;
            pet.MouseLeftButtonUp += (s, e) =>
            {
                bool open = press.HasValue && doubleClick && !dragging;
                pet.ReleaseMouseCapture();
                if (open) OpenChat();
            };
            pet.LostMouseCapture += (s, e) => EndDrag();

            var exit = new MenuItem();
            exit.Tag = "Exit";
            exit.Click += (s, e) => Close();
            pet.ContextMenu = new ContextMenu { Items = { exit } };
            ConfigureWandering();
        }

        private void UpdateRest(EngineState state)
        {
            bool shouldSleep = state == EngineState.Unloaded || state == EngineState.Error;
            if (shouldSleep == sleeping) return;
            sleeping = shouldSleep;
            if (dragging) return;
            PauseWalk();
            bubble.IsOpen = false;
            peeking = false;
            frameIndex = 0;
            ShowNextFrame();
            timer.Start();
            if (pet.IsMouseOver) CheckHead(Mouse.GetPosition(this));
        }

        // Normalized head bounds for the upright and reclining artwork.
        internal static bool OverHead(Point p, bool asleep)
        {
            return asleep ? new Rect(.38, .30, .56, .66).Contains(p)
                          : new Rect(.23, 0, .54, .57).Contains(p);
        }

        private void CheckHead(Point position)
        {
            SetGreeting(OverHead(new Point(position.X / Width, position.Y / Height), sleeping));
        }

        private void SetGreeting(bool visible)
        {
            if (dragging || visible == bubble.IsOpen) return;
            if (visible)
            {
                greetingText.Text = L10n.Get("Pet");
                bubble.HorizontalOffset = sleeping ? Width * .16 : 0;
                bubble.VerticalOffset = sleeping ? Height * .28 : 0;
            }
            bubble.IsOpen = visible;
            if (sleeping)
            {
                peeking = visible;
                frameIndex = visible ? 12 : 0;
                ShowNextFrame();
                timer.Start();
                return;
            }
            if (visible)
            {
                timer.Stop();
                pet.Source = greeting;
            }
            else
            {
                ShowNextFrame();
                timer.Start();
            }
        }

        private async void OpenChat()
        {
            SetGreeting(false);
            if (chat == null)
            {
                chat = new ChatWindow(engine);
                chat.Closed += (s, e) => chat = null;
            }
            chat.Show();
            chat.WindowState = WindowState.Normal;
            chat.Activate();
            chat.Input.Focus();
            if (engine.State == EngineState.Unloaded || engine.State == EngineState.Error)
            {
                try { await engine.RunAsync(); }
                catch (InvalidOperationException) { /* Caption shows retry state. */ }
            }
        }

        private void ShowNextFrame()
        {
            if (sleeping && !dragging)
            {
                pet.Source = rest[frameIndex];
                if (peeking)
                {
                    if (frameIndex == 14) timer.Stop();
                    else timer.Interval = TimeSpan.FromMilliseconds(frameIndex++ == 12 ? 140 : 200);
                }
                else
                {
                    frameIndex = (frameIndex + 1) % 12;
                    timer.Interval = TimeSpan.FromMilliseconds(300);
                }
                return;
            }
            if ((dragging || strolling) && direction != 0)
            {
                pet.Source = walk[frameIndex];
                timer.Interval = TimeSpan.FromMilliseconds(115);
                frameIndex = (frameIndex + 1) % walk.Length;
                return;
            }
            var frame = idle.Frames[frameIndex];
            pet.Source = frame;
            // GIF frame delays are stored in hundredths of a second.
            var metadata = frame.Metadata as BitmapMetadata;
            int delay = Convert.ToInt32(metadata?.GetQuery("/grctlext/Delay"));
            timer.Interval = TimeSpan.FromMilliseconds(delay > 0 ? delay * 10 : 100);
            frameIndex = (frameIndex + 1) % idle.Frames.Count;
        }

        private void OnPetMove(object sender, MouseEventArgs e)
        {
            if (!press.HasValue)
            {
                CheckHead(e.GetPosition(this));
                return;
            }
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                pet.ReleaseMouseCapture();
                return;
            }
            MovePet(e.GetPosition(this) - press.Value);
        }

        private void MovePet(Vector delta)
        {
            if (!dragging && Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;

            if (!dragging)
            {
                SetGreeting(false);
                dragging = true;
                frameIndex = 0;
                ShowNextFrame();
                timer.Start();
            }
            Left += delta.X;
            Top += delta.Y;

            // Measure reversals from the furthest horizontal point, ignoring small jitters.
            double dx = Left - turnAnchor;
            if (Math.Abs(dx) >= 6)
            {
                bool startWalk = direction == 0;
                direction = Math.Sign(dx);
                facing.ScaleX = direction;
                if (startWalk)
                {
                    frameIndex = 0;
                    ShowNextFrame();
                }
            }
            if (direction * dx > 0) turnAnchor = Left;
        }

        private void EndDrag()
        {
            press = null;
            if (!dragging) return;
            dragging = false;
            direction = 0;
            facing.ScaleX = 1;
            peeking = false;
            frameIndex = 0;
            ShowNextFrame();
            timer.Start();
            KeepOnScreen();
            if (pet.IsMouseOver) CheckHead(Mouse.GetPosition(this));
        }

        internal void ApplyPetSize()
        {
            double side = Preferences.PetSide;
            if (Width == side) return;
            PauseWalk();
            SetGreeting(false);
            // Anchor the bottom center so the pet stays on the same desktop baseline.
            double left = Left + (Width - side) / 2;
            double top = Top + Height - side;
            Width = Height = side;
            Left = left;
            Top = top;
            KeepOnScreen();
            if (pet.IsMouseOver) CheckHead(Mouse.GetPosition(this));
        }

        private void KeepOnScreen()
        {
            var source = PresentationSource.FromVisual(this);
            if (source == null) return;
            var area = Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle).WorkingArea;
            var bounds = Rect.Transform(new Rect(area.X, area.Y, area.Width, area.Height),
                source.CompositionTarget.TransformFromDevice);
            Left = Math.Max(bounds.Left, Math.Min(Left, bounds.Right - Width));
            Top = Math.Max(bounds.Top, Math.Min(Top, bounds.Bottom - Height));
        }
    }
}
