using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using BackstageLoop.Audio;
using BackstageLoop.Shell;
using BackstageLoop.Ui;

namespace BackstageLoop
{
    /// <summary>One entry in the "Listen to" / "Send to" drop-downs.</summary>
    public sealed record DeviceOption(string Id, string Name);

    public partial class MainWindow : Window
    {
        public static string AppVersion => typeof(MainWindow).Assembly.GetName().Version?.ToString(3) ?? "";

        private static readonly string[] FreqLabels = { "31", "62", "125", "250", "500", "1k", "2k", "4k", "8k", "16k" };

        private static readonly (string Name, float[] Gains)[] Presets =
        {
            ("Flat",        new float[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }),
            ("Bass Boost",  new float[] { 6, 5, 4, 2, 0, 0, 0, 0, 0, 0 }),
            ("Movie",       new float[] { 4, 3, 1, 0, -1, 1, 3, 3, 2, 1 }),
            ("Music",       new float[] { 3, 2, 1, 0, -1, 0, 1, 2, 3, 3 }),
            ("Clear Voice", new float[] { -4, -3, -2, 0, 2, 4, 4, 3, 1, 0 }),
            ("Gaming",      new float[] { 3, 2, 0, -1, 0, 2, 3, 4, 3, 2 }),
            ("Night",       new float[] { -4, -3, -2, 0, 0, 1, 2, 2, 0, -1 })
        };

        private readonly AppSettings settings;
        private readonly AudioMirror mirror = new AudioMirror();
        private readonly DeviceWatcher deviceWatcher = new DeviceWatcher();
        private int ticksSinceFullScan;
        private readonly TrayIcon tray;
        private readonly DispatcherTimer watchdog = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        private readonly DispatcherTimer meterTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        private readonly DispatcherTimer saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };

        private readonly List<(Slider Slider, TextBlock Db)> bands = new List<(Slider, TextBlock)>();
        private readonly List<RadioButton> presetChips = new List<RadioButton>();
        private RadioButton customChip = null!;

        private List<AudioDevice> devices = new List<AudioDevice>();
        private string? runningSourceId;
        private string? runningTargetId;
        private string status = "Stopped";
        private string? lastError;
        private bool exiting;
        private bool cleanedUp;
        private bool rendering;
        private string lastDeviceKey = "\u0001";
        private double lastMeterWidth = -1;
        private bool? eqLookOn;
        private DateTime mutedAtUtc;

        public MainWindow(AppSettings settings)
        {
            this.settings = settings;
            InitializeComponent();
            var windowIcon = AppIcon.ForWindow();
            if (windowIcon != null) Icon = windowIcon;
            Title = "BackstageLoop " + AppVersion;
            NavVersion.Text = "v" + AppVersion;
            AboutVersion.Text = "BackstageLoop version " + AppVersion;

            BuildEqualizer();
            WireControls();

            SourceInitialized += (_, _) => DarkTitleBar.Apply(this);
            IsVisibleChanged += (_, _) => UpdateLiveVisuals();
            StateChanged += (_, _) => UpdateLiveVisuals();
            Root.SizeChanged += (_, _) => UpdateColumns();

            tray = new TrayIcon(ShowFromTray, SetOutputMode, ExitApp);

            mirror.Equalizer.SetGains(settings.EqGains);
            mirror.Equalizer.Enabled = settings.EqEnabled;
            mirror.SetVolume(settings.Volume);
            mirror.SetMuted(settings.Muted);
            // If the app ever crashes while it has the headset muted, give the sound back on the way out.
            App.EmergencyRelease = () =>
            {
                string? muted = settings.MutedDeviceId;
                if (muted != null) EndpointMute.SetMuted(muted, false);
            };
            mirror.Faulted += message => Dispatcher.BeginInvoke(new Action(() => OnMirrorFault(message)));

            watchdog.Tick += (_, _) => Watchdog();
            meterTimer.Tick += (_, _) => UpdateMeter();
            saveTimer.Tick += (_, _) => { saveTimer.Stop(); settings.Save(); };

            // If the app closed unexpectedly while it had the headset muted, give the sound back first.
            if (settings.MutedDeviceId != null)
            {
                EndpointMute.SetMuted(settings.MutedDeviceId, false);
                settings.MutedDeviceId = null;
                settings.Save();
            }

            RefreshDevices();
            if (settings.MirrorEnabled) TryStart();
            else PushState();
            watchdog.Start();
            UpdateLiveVisuals();
        }

        // ---------- Mirroring ----------

        private bool RefreshDevices()
        {
            List<AudioDevice> fresh;
            try { fresh = DeviceService.GetOutputs(); }
            catch { fresh = new List<AudioDevice>(); }
            bool changed = !fresh.SequenceEqual(devices);
            devices = fresh;
            return changed;
        }

        private string? ResolveSourceId()
        {
            if (settings.SourceId is null || settings.SourceId == DeviceService.DefaultSourceId)
                return devices.FirstOrDefault(d => d.IsDefault)?.Id ?? DeviceService.GetDefaultOutputId();
            return devices.Any(d => d.Id == settings.SourceId) ? settings.SourceId : null;
        }

        private string? ResolveTargetId()
        {
            if (settings.TargetId != null)
                return devices.Any(d => d.Id == settings.TargetId) ? settings.TargetId : null;
            return DeviceService.FindSoundbar(devices)?.Id;
        }

        private void TryStart()
        {
            RefreshDevices();
            string? sourceId = ResolveSourceId();
            string? targetId = ResolveTargetId();

            if (targetId == null)
            {
                mirror.Stop();
                status = "Waiting for soundbar";
                lastError = null;
            }
            else if (sourceId == null)
            {
                mirror.Stop();
                status = "Waiting for source";
                lastError = null;
            }
            else if (sourceId == targetId)
            {
                mirror.Stop();
                status = "Error";
                lastError = "Windows is already playing straight to the soundbar, so there is nothing to mirror. "
                          + "Set your headset as the Windows output, or pick it under \"Listen to\".";
            }
            else
            {
                try
                {
                    mirror.Start(sourceId, targetId, settings.LatencyMs);
                    runningSourceId = sourceId;
                    runningTargetId = targetId;
                    status = "Mirroring";
                    lastError = null;
                }
                catch (Exception ex)
                {
                    mirror.Stop();
                    status = "Error";
                    lastError = ex.Message;
                }
            }
            ApplyHeadsetMute();
            PushState();
        }

        private void StopMirror()
        {
            mirror.Stop();
            runningSourceId = runningTargetId = null;
            status = "Stopped";
            lastError = null;
            ApplyHeadsetMute();
            PushState();
        }

        private void SetOutputMode(string mode)
        {
            if (!OutputModes.IsValid(mode)) return;
            settings.OutputMode = mode;
            lastError = null;
            if (!settings.MirrorEnabled) StopMirror();
            else if (mirror.IsRunning) { ApplyHeadsetMute(); PushState(); }
            else TryStart();
            ScheduleSave();
        }

        /// <summary>
        /// "Soundbar only" = mirror running + headset muted. The headset is muted only while the
        /// soundbar is actually playing, so losing the soundbar always gives the sound back to the headset.
        /// </summary>
        private void ApplyHeadsetMute()
        {
            string? want = !exiting && settings.OutputMode == OutputModes.Soundbar && mirror.IsRunning
                ? runningSourceId
                : null;
            if (want == settings.MutedDeviceId) return;

            if (settings.MutedDeviceId != null) EndpointMute.SetMuted(settings.MutedDeviceId, false);
            settings.MutedDeviceId = null;

            // If you had already muted it yourself, leave it alone (and don't unmute it later).
            if (want != null && EndpointMute.IsMuted(want) == false && EndpointMute.SetMuted(want, true))
            {
                settings.MutedDeviceId = want;
                mutedAtUtc = DateTime.UtcNow;
            }
            settings.Save(); // saved straight away so a crash can't leave the headset muted
        }

        private void OnMirrorFault(string message)
        {
            mirror.Stop();
            status = "Reconnecting";
            lastError = message;
            ApplyHeadsetMute(); // soundbar gone: headset gets the sound back
            PushState();
        }

        /// <summary>Restarts after unplugging/replugging, sleep, or a change of Windows default output.</summary>
        private void Watchdog()
        {
            // Devices are only listed again when Windows reports a change (plus a safety check once a minute).
            bool changed = false;
            if (deviceWatcher.TakeChanged() || !deviceWatcher.IsWatching || ++ticksSinceFullScan >= 30)
            {
                ticksSinceFullScan = 0;
                changed = RefreshDevices();
            }
            if (settings.MirrorEnabled)
            {
                bool restart = !mirror.Healthy
                               || ResolveSourceId() != runningSourceId
                               || ResolveTargetId() != runningTargetId;
                if (restart) { TryStart(); return; }
            }

            // Some drivers also silence the copy the app takes when the device is muted.
            // If the soundbar has had only silence for 5 s while apps are audibly playing to the headset, undo the mute.
            if (settings.MutedDeviceId != null && mirror.IsRunning)
            {
                DateTime since = mirror.LastSoundUtc > mutedAtUtc ? mirror.LastSoundUtc : mutedAtUtc;
                if (DateTime.UtcNow - since > TimeSpan.FromSeconds(5) && SessionActivity.AnyAppAudible(settings.MutedDeviceId))
                {
                    settings.OutputMode = OutputModes.Both;
                    ApplyHeadsetMute();
                    lastError = "On this PC, muting the headset also silences the sound sent to the soundbar, so "
                              + "\"Soundbar only\" can't work this way. Switched back to headset + soundbar. "
                              + "Turn the headset down with its own volume knob instead.";
                    PushState();
                    return;
                }
            }
            if (changed) PushState();
        }

        // ---------- UI: building and wiring ----------

        private void BuildEqualizer()
        {
            foreach (var (name, gains) in Presets)
                PresetChips.Children.Add(MakeChip(name, gains));
            customChip = MakeChip("Custom", null);
            customChip.IsEnabled = false;
            customChip.Visibility = Visibility.Collapsed;
            PresetChips.Children.Add(customChip);

            for (int i = 0; i < FreqLabels.Length; i++)
            {
                int band = i;
                var db = new TextBlock
                {
                    Text = "0",
                    FontSize = 12,
                    Height = 16,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                db.SetResourceReference(TextBlock.ForegroundProperty, "Text2Brush");

                var slider = new Slider
                {
                    Orientation = Orientation.Vertical,
                    Minimum = -12,
                    Maximum = 12,
                    SmallChange = 0.5,
                    LargeChange = 3,
                    TickFrequency = 0.5,
                    IsSnapToTickEnabled = true,
                    Width = 20,
                    Height = 180,
                    Margin = new Thickness(0, 10, 0, 10),
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                slider.SetResourceReference(StyleProperty, "AppSlider");
                System.Windows.Automation.AutomationProperties.SetName(slider, FreqLabels[i] + " Hz");
                SliderHelper.EnableClickAndDrag(slider);
                slider.ValueChanged += (_, e) => Safe(() => OnBandChanged(band, e.NewValue));
                slider.MouseDoubleClick += (_, _) => slider.Value = 0; // double-click resets the band

                var freq = new TextBlock
                {
                    Text = FreqLabels[i],
                    FontSize = 12,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                freq.SetResourceReference(TextBlock.ForegroundProperty, "Text3Brush");

                var column = new StackPanel { Margin = new Thickness(3, 0, 3, 0) };
                column.Children.Add(db);
                column.Children.Add(slider);
                column.Children.Add(freq);
                EqBands.Children.Add(column);
                bands.Add((slider, db));
            }
        }

        private RadioButton MakeChip(string name, float[]? gains)
        {
            var chip = new RadioButton { Content = name, Tag = name };
            chip.SetResourceReference(StyleProperty, "Chip");
            if (gains != null) chip.Click += (_, _) => Safe(() => ApplyPreset(name, gains));
            presetChips.Add(chip);
            return chip;
        }

        private void WireControls()
        {
            NavMirror.Checked += (_, _) => ShowPage(PageMirror);
            NavEq.Checked += (_, _) => ShowPage(PageEq);
            NavSettings.Checked += (_, _) => ShowPage(PageSettings);

            foreach (var seg in new[] { SegHeadset, SegBoth, SegSoundbar })
                seg.Click += (s, _) => Safe(() => SetOutputMode((string)((RadioButton)s).Tag));

            RefreshBtn.Click += (_, _) => Safe(() =>
            {
                RefreshDevices();
                if (settings.MirrorEnabled && !mirror.IsRunning) TryStart(); else PushState();
            });

            SourceSel.SelectionChanged += (_, _) => { if (!rendering) Safe(OnDevicesPicked); };
            TargetSel.SelectionChanged += (_, _) => { if (!rendering) Safe(OnDevicesPicked); };

            SliderHelper.EnableClickAndDrag(VolumeSlider);
            VolumeSlider.ValueChanged += (_, e) =>
            {
                VolumeVal.Text = ((int)Math.Round(e.NewValue)).ToString(CultureInfo.InvariantCulture) + "%";
                if (rendering) return;
                Safe(() =>
                {
                    settings.Volume = (float)(e.NewValue / 100.0);
                    mirror.SetVolume(settings.Volume);
                    ScheduleSave(); // no full refresh while dragging
                });
            };
            MuteBtn.Click += (_, _) => Safe(() =>
            {
                settings.Muted = !settings.Muted;
                mirror.SetMuted(settings.Muted);
                PushState();
                ScheduleSave();
            });

            foreach (var link in new[] { LinkWebsite, LinkGitHub, LinkCoffee })
                link.Click += (s, _) => OpenLink((string)((Button)s).Tag);

            EqToggle.Click += (_, _) => Safe(() =>
            {
                settings.EqEnabled = EqToggle.IsChecked == true;
                mirror.Equalizer.Enabled = settings.EqEnabled;
                PushState();
                ScheduleSave();
            });
            EqReset.Click += (_, _) => Safe(() => ApplyPreset("Flat", Presets[0].Gains));

            SetStartup.Click += (_, _) => Safe(() =>
            {
                StartupRegistration.Set(SetStartup.IsChecked == true);
                PushState();
            });
            SetMinimized.Click += (_, _) => Safe(() =>
            {
                settings.StartMinimized = SetMinimized.IsChecked == true;
                PushState();
                ScheduleSave();
            });
            SetTray.Click += (_, _) => Safe(() =>
            {
                settings.CloseToTray = SetTray.IsChecked == true;
                PushState();
                ScheduleSave();
            });

            // The buffer restarts the stream, so (like before) it is applied when you let go of the slider.
            SliderHelper.EnableClickAndDrag(LatencySlider);
            LatencySlider.ValueChanged += (_, e) =>
            {
                LatencyVal.Text = ((int)Math.Round(e.NewValue)).ToString(CultureInfo.InvariantCulture) + " ms";
                if (rendering || Mouse.LeftButton == MouseButtonState.Pressed) return;
                Safe(CommitLatency); // keyboard
            };
            LatencySlider.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler((_, _) => Safe(CommitLatency)), true);
        }

        // ---------- UI: user actions ----------

        /// <summary>Runs a UI action; an unexpected error shows in the notice bar instead of crashing the app.</summary>
        private void Safe(Action action)
        {
            try { action(); }
            catch (Exception ex)
            {
                lastError = ex.Message;
                PushState();
            }
        }

        private void OnDevicesPicked()
        {
            settings.SourceId = NullIfEmpty(SourceSel.SelectedValue as string) ?? DeviceService.DefaultSourceId;
            settings.TargetId = NullIfEmpty(TargetSel.SelectedValue as string);
            if (settings.MirrorEnabled) TryStart(); else PushState();
            ScheduleSave();
        }

        private void OnBandChanged(int band, double gain)
        {
            ShowBandValue(bands[band].Db, gain);
            if (rendering) return;
            MarkPreset("Custom");
            mirror.Equalizer.SetGain(band, (float)gain);
            settings.EqGains = mirror.Equalizer.Gains;
            settings.EqPreset = "Custom";
            ScheduleSave();
        }

        private void ApplyPreset(string name, float[] gains)
        {
            mirror.Equalizer.SetGains(gains);
            settings.EqGains = mirror.Equalizer.Gains;
            settings.EqPreset = name;
            PushState();
            ScheduleSave();
        }

        private void CommitLatency()
        {
            int value = Math.Clamp((int)Math.Round(LatencySlider.Value), 20, 200);
            if (value == settings.LatencyMs) return;
            settings.LatencyMs = value;
            if (mirror.IsRunning) TryStart(); else PushState();
            ScheduleSave();
        }

        private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;

        // ---------- UI: rendering ----------

        private void PushState()
        {
            UpdateTray();
            Render();
        }

        private void Render()
        {
            rendering = true;
            try
            {
                bool running = mirror.IsRunning;
                bool enabled = settings.MirrorEnabled;
                string mode = settings.OutputMode;

                // Status
                string label = running ? (mode == OutputModes.Soundbar ? "Soundbar only" : "Mirroring")
                                       : (enabled ? status : "Headset only");
                StatusText.Text = label;
                NavStatus.Text = label;
                DotState dot = running ? DotState.On
                             : status == "Error" ? DotState.Error
                             : enabled ? DotState.Wait
                             : DotState.Off;
                NavDot.State = dot;
                PillDot.State = dot;
                StatusPill.SetResourceReference(Border.BackgroundProperty,
                    dot == DotState.On ? "AccentSoftBrush" : dot == DotState.Error ? "DangerBgBrush" : "ControlBrush");
                StatusText.SetResourceReference(TextBlock.ForegroundProperty,
                    dot == DotState.On ? "AccentHoverBrush" : dot == DotState.Error ? "DangerBrush" : "Text2Brush");

                SegHeadset.IsChecked = mode == OutputModes.Headset;
                SegBoth.IsChecked = mode == OutputModes.Both;
                SegSoundbar.IsChecked = mode == OutputModes.Soundbar;

                if (running && mode == OutputModes.Soundbar)
                {
                    bool headsetMuted = runningSourceId != null && EndpointMute.IsMuted(runningSourceId) == true;
                    HeroTitle.Text = "Soundbar only";
                    HeroSub.Text = headsetMuted
                        ? mirror.SourceName + " is muted. Everything plays on " + mirror.TargetName + "."
                        : "Playing on " + mirror.TargetName + ". Your headset was already muted, so it stays that way.";
                }
                else if (running)
                {
                    HeroTitle.Text = "Headset + soundbar";
                    HeroSub.Text = "Copying everything playing on " + mirror.SourceName + " to " + mirror.TargetName + ".";
                }
                else if (!enabled)
                {
                    HeroTitle.Text = "Headset only";
                    HeroSub.Text = "The soundbar is off. Pick Both or Soundbar to send it your audio.";
                }
                else if (status == "Waiting for soundbar")
                {
                    HeroTitle.Text = "Waiting for your soundbar…";
                    HeroSub.Text = settings.TargetId == null
                        ? "Plug it in, or pick it under \"Send to\" below. Mirroring starts on its own."
                        : "It isn't connected right now. Mirroring starts on its own when it's back.";
                }
                else if (status == "Reconnecting")
                {
                    HeroTitle.Text = "Reconnecting…";
                    HeroSub.Text = "A device dropped out. Trying again every couple of seconds.";
                }
                else
                {
                    HeroTitle.Text = "Not mirroring";
                    HeroSub.Text = "Check the devices below.";
                }

                ErrorBar.Visibility = string.IsNullOrEmpty(lastError) ? Visibility.Collapsed : Visibility.Visible;
                ErrorText.Text = lastError ?? "";

                FillDeviceLists();

                // Volume
                if (!SliderHelper.IsDragging(VolumeSlider))
                {
                    VolumeSlider.Value = Math.Round(settings.Volume * 100);
                    VolumeVal.Text = ((int)VolumeSlider.Value).ToString(CultureInfo.InvariantCulture) + "%";
                }
                VolWaves.Visibility = settings.Muted ? Visibility.Collapsed : Visibility.Visible;
                VolCross.Visibility = settings.Muted ? Visibility.Visible : Visibility.Collapsed;
                if (settings.Muted) MuteBtn.SetResourceReference(ForegroundProperty, "AccentHoverBrush");
                else MuteBtn.ClearValue(ForegroundProperty);

                // Equalizer
                EqToggle.IsChecked = settings.EqEnabled;
                SetEqLook(settings.EqEnabled);
                for (int i = 0; i < bands.Count; i++)
                {
                    var (slider, db) = bands[i];
                    if (SliderHelper.IsDragging(slider)) continue;
                    slider.Value = i < settings.EqGains.Length ? settings.EqGains[i] : 0;
                    ShowBandValue(db, slider.Value);
                }
                MarkPreset(settings.EqPreset);

                // Settings
                SetStartup.IsChecked = StartupRegistration.IsEnabled();
                SetMinimized.IsChecked = settings.StartMinimized;
                SetTray.IsChecked = settings.CloseToTray;
                if (!SliderHelper.IsDragging(LatencySlider))
                {
                    LatencySlider.Value = settings.LatencyMs;
                    LatencyVal.Text = settings.LatencyMs.ToString(CultureInfo.InvariantCulture) + " ms";
                }
            }
            finally
            {
                rendering = false;
            }
        }

        private void FillDeviceLists()
        {
            string? detected = DeviceService.FindSoundbar(devices)?.Name;
            string key = string.Join("\n", devices.Select(d => d.Id + "\t" + d.Name + "\t" + d.IsDefault)) + "\n" + detected;

            // Don't rebuild a list while it is open.
            if (key != lastDeviceKey && !SourceSel.IsDropDownOpen && !TargetSel.IsDropDownOpen)
            {
                lastDeviceKey = key;
                var def = devices.FirstOrDefault(d => d.IsDefault);

                var sources = new List<DeviceOption>
                {
                    new DeviceOption(DeviceService.DefaultSourceId, "Windows default" + (def != null ? " (" + def.Name + ")" : ""))
                };
                sources.AddRange(devices.Select(d => new DeviceOption(d.Id, d.Name)));
                SourceSel.ItemsSource = sources;

                var targets = new List<DeviceOption>
                {
                    new DeviceOption("", "Auto-detect soundbar" + (detected != null ? " (" + detected + ")" : " (none found, pick one)"))
                };
                targets.AddRange(devices.Select(d => new DeviceOption(d.Id, d.Name)));
                TargetSel.ItemsSource = targets;
            }
            SourceSel.SelectedValue = settings.SourceId ?? DeviceService.DefaultSourceId;
            TargetSel.SelectedValue = settings.TargetId ?? "";
        }

        private static void ShowBandValue(TextBlock db, double v)
        {
            string text;
            if (v == 0) text = "0";
            else
            {
                text = (v % 1 != 0 ? v.ToString("0.0", CultureInfo.InvariantCulture) : v.ToString("0", CultureInfo.InvariantCulture));
                if (v > 0) text = "+" + text;
            }
            db.Text = text;
            db.SetResourceReference(TextBlock.ForegroundProperty, v > 0 ? "AccentHoverBrush" : "Text2Brush");
        }

        private void MarkPreset(string name)
        {
            foreach (var chip in presetChips) chip.IsChecked = (string)chip.Tag == name;
            customChip.Visibility = name == "Custom" ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>EQ switched off: bands fade and lose most of their colour, like the old grayscale filter.</summary>
        private void SetEqLook(bool on)
        {
            if (eqLookOn == on) return; // changing resources makes WPF redraw, so only do it on a real change
            eqLookOn = on;
            EqBands.Opacity = on ? 1.0 : 0.45;
            if (on)
            {
                EqBands.Resources.Remove("AccentBrush");
                EqBands.Resources.Remove("AccentHoverBrush");
            }
            else
            {
                EqBands.Resources["AccentBrush"] = FindResource("AccentMutedBrush");
                EqBands.Resources["AccentHoverBrush"] = FindResource("AccentHoverMutedBrush");
            }
        }

        private void UpdateTray() => tray.Update(settings.OutputMode, mirror.IsRunning);

        private void ScheduleSave()
        {
            saveTimer.Stop();
            saveTimer.Start();
        }

        // ---------- UI: pages, layout and live visuals ----------

        private void ShowPage(FrameworkElement page)
        {
            foreach (var p in new FrameworkElement[] { PageMirror, PageEq, PageSettings })
                p.Visibility = p == page ? Visibility.Visible : Visibility.Collapsed;

            // One-shot fade-in (0.18 s), the same as the old page transition.
            var ease = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
            if (page.RenderTransform is TranslateTransform shift)
                shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(6, 0, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });

            UpdateLiveVisuals();
        }

        /// <summary>Below 860 px the two Mirror cards stack, as they did before.</summary>
        private void UpdateColumns()
        {
            bool single = Root.ActualWidth <= 860;
            var cols = CardsGrid.ColumnDefinitions;
            cols[1].Width = new GridLength(single ? 0 : 12);
            cols[2].Width = single ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
            Grid.SetColumn(VolumeCard, single ? 0 : 2);
            Grid.SetRow(VolumeCard, single ? 1 : 0);
            VolumeCard.Margin = new Thickness(0, single ? 12 : 0, 0, 0);
        }

        /// <summary>
        /// The level meter and the status pulse only run while the window is on screen.
        /// In the tray or minimised the app draws nothing, so it adds no work for the Desktop Window Manager.
        /// </summary>
        private void UpdateLiveVisuals()
        {
            bool onScreen = IsVisible && WindowState != WindowState.Minimized;
            NavDot.SetAnimationsAllowed(onScreen);
            PillDot.SetAnimationsAllowed(onScreen);

            bool meterVisible = onScreen && PageMirror.Visibility == Visibility.Visible;
            mirror.MeterEnabled = meterVisible; // no level maths on the audio thread when nobody can see it
            if (meterVisible)
            {
                if (!meterTimer.IsEnabled) meterTimer.Start();
            }
            else
            {
                meterTimer.Stop();
                SetMeterWidth(0);
            }
        }

        private void UpdateMeter()
        {
            float v = mirror.IsRunning ? mirror.Peak : 0f;
            // Square-root curve so quiet audio still moves the meter.
            double pct = Math.Min(1.0, Math.Sqrt(Math.Max(0f, v)));
            SetMeterWidth(Math.Round(pct * MeterTrack.ActualWidth));
        }

        private void SetMeterWidth(double width)
        {
            if (width == lastMeterWidth) return; // unchanged: don't make WPF redraw anything
            lastMeterWidth = width;
            MeterFill.Width = width;
        }

        /// <summary>Opens one of the About links in the default browser. Only these fixed addresses are ever opened.</summary>
        private static void OpenLink(string url)
        {
            if (url != AppLinks.Website && url != AppLinks.GitHub && url != AppLinks.Coffee) return;
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true })?.Dispose(); }
            catch { /* no browser registered */ }
        }

        // ---------- Window / lifetime ----------

        public void ShowFromTray()
        {
            Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (!exiting && settings.CloseToTray)
            {
                e.Cancel = true;
                Hide();
                tray.ShowHintOnce();
                return;
            }
            base.OnClosing(e);
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            if (!exiting) ExitApp();
        }

        private void ExitApp()
        {
            exiting = true;
            if (!cleanedUp)
            {
                cleanedUp = true;
                watchdog.Stop();
                meterTimer.Stop();
                saveTimer.Stop();
                mirror.Stop();
                ApplyHeadsetMute(); // exiting: always hand the sound back to the headset
                settings.Save();
                mirror.Dispose();
                deviceWatcher.Dispose();
                tray.Dispose();
            }
            System.Windows.Application.Current.Shutdown();
        }
    }
}
