using AFMediaBar.Classes.Services;
using AFMediaBar.Resources;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace AFMediaBar.Components;

/// <summary>
/// Reveals a long single-line title on hover, without moving its viewport or neighbouring controls.
/// Put the text in a constrained Canvas with ClipToBounds=True; the text keeps its existing name and bindings.
/// </summary>
public static class HoverTitleMarquee
{
    private static readonly ConditionalWeakTable<TextBlock, Interaction> Interactions = new();
    // Observe dependency properties through self bindings. Component descriptors keep process-wide
    // component/handler tables; a reusable title should never enter such a strong subscription path.
    private static readonly DependencyProperty ObservedTextProperty = DependencyProperty.RegisterAttached(
        "ObservedText", typeof(string), typeof(HoverTitleMarquee), new PropertyMetadata(null, ObservedTextChanged));
    private static readonly DependencyProperty ObservedStrengthProperty = DependencyProperty.RegisterAttached(
        "ObservedStrength", typeof(double), typeof(HoverTitleMarquee), new PropertyMetadata(1d, ObservedStrengthChanged));
    public static readonly DependencyProperty EnabledProperty = DependencyProperty.RegisterAttached(
        "Enabled", typeof(bool), typeof(HoverTitleMarquee), new PropertyMetadata(false, OnEnabledChanged));
    public static void SetEnabled(DependencyObject target, bool value) => target.SetValue(EnabledProperty, value);
    public static bool GetEnabled(DependencyObject target) => (bool)target.GetValue(EnabledProperty);

    public static readonly DependencyProperty AutoScrollProperty = DependencyProperty.RegisterAttached(
        "AutoScroll", typeof(bool), typeof(HoverTitleMarquee), new PropertyMetadata(false, (sender, e) =>
        {
            if (sender is TextBlock text && Interactions.TryGetValue(text, out var interaction))
                interaction.TextChanged();
        }));
    public static bool GetAutoScroll(DependencyObject target) => (bool)target.GetValue(AutoScrollProperty);
    public static void SetAutoScroll(DependencyObject target, bool value) => target.SetValue(AutoScrollProperty, value);
    // A lyric has less time on screen than a track title; give its hidden end an earlier reveal.
    public static readonly DependencyProperty LyricTimingProperty = DependencyProperty.RegisterAttached(
        "LyricTiming", typeof(bool), typeof(HoverTitleMarquee), new PropertyMetadata(false));
    public static bool GetLyricTiming(DependencyObject target) => (bool)target.GetValue(LyricTimingProperty);
    public static void SetLyricTiming(DependencyObject target, bool value) => target.SetValue(LyricTimingProperty, value);

    internal static (double Distance, TimeSpan Travel) ResolveAutomaticTravel(double naturalWidth, double viewportWidth, bool lyric = false)
    {
        var distance = Math.Max(0, naturalWidth - viewportWidth);
        if (!double.IsFinite(distance) || viewportWidth <= 0 || distance < 2) return (0, TimeSpan.Zero);
        return (distance, TimeSpan.FromSeconds(Math.Max(0.5, distance / (lyric ? 64 : 28))));
    }

    private static void ObservedTextChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is TextBlock text && Interactions.TryGetValue(text, out var interaction))
            interaction.TextChanged();
    }

    private static void ObservedStrengthChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is TextBlock text && Interactions.TryGetValue(text, out var interaction))
            interaction.MotionChanged();
    }

    private static void OnEnabledChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not TextBlock text) return;
        if ((bool)e.NewValue) Interactions.GetValue(text, static target => new Interaction(target)).Attach();
        else if (Interactions.TryGetValue(text, out var interaction)) interaction.Detach();
    }

    internal static DoubleAnimationUsingKeyFrames CreateTitleLoop(double period, double pixelsPerSecond)
    {
        var startPause = TimeSpan.FromSeconds(.65);
        var travel = TimeSpan.FromSeconds(period / pixelsPerSecond);
        var loop = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever };
        loop.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        loop.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(startPause)));
        loop.KeyFrames.Add(new LinearDoubleKeyFrame(-period, KeyTime.FromTimeSpan(startPause + travel)));
        return loop;
    }

    private sealed class TitleLoopCopy : TextBlock
    {
        protected override System.Windows.Automation.Peers.AutomationPeer? OnCreateAutomationPeer() => null;
    }


    private sealed class Interaction(TextBlock text)
    {
        private readonly DispatcherTimer _delay = new(DispatcherPriority.Background, text.Dispatcher)
        { Interval = TimeSpan.FromMilliseconds(560) };
        private FrameworkElement? _viewport;
        private TranslateTransform? _translation;
        private TextBlock? _loopCopy;
        private Transform? _originalTransform;
        private TextTrimming _originalTrimming;
        private HorizontalAlignment _originalAlignment;
        private double _originalWidth;
        private bool _originalToolTipEnabled;
        private bool _attached;
        private bool _observing;
        private bool _expanded;
        private long _version;

        internal void Attach()
        {
            if (_attached) return;
            _attached = true;
            text.Loaded += Loaded;
            text.Unloaded += Unloaded;
            text.MouseEnter += MouseEnter;
            text.MouseLeave += MouseLeave;
            _delay.Tick += Delay_Tick;
            if (text.IsLoaded) Observe();
        }

        internal void Detach()
        {
            if (!_attached) return;
            StopObserving();
            text.Loaded -= Loaded;
            text.Unloaded -= Unloaded;
            text.MouseEnter -= MouseEnter;
            text.MouseLeave -= MouseLeave;
            _delay.Tick -= Delay_Tick;
            _attached = false;
        }

        private void Loaded(object sender, RoutedEventArgs e) => Observe();
        private void Unloaded(object sender, RoutedEventArgs e) => StopObserving();
        private void Observe()
        {
            if (_observing) return;
            _observing = true;
            _viewport = VisualTreeHelper.GetParent(text) as FrameworkElement;
            if (_viewport is not null)
            {
                _viewport.SizeChanged += Viewport_SizeChanged;
                _viewport.IsVisibleChanged += Viewport_VisibilityChanged;
            }
            BindingOperations.SetBinding(text, ObservedTextProperty,
                new Binding(nameof(TextBlock.Text)) { RelativeSource = RelativeSource.Self, Mode = BindingMode.OneWay });
            BindingOperations.SetBinding(text, ObservedStrengthProperty,
                new Binding { RelativeSource = RelativeSource.Self,
                    Path = new PropertyPath("(0)", GlassControlMotion.MotionStrengthProperty), Mode = BindingMode.OneWay }); ScheduleReveal();
        }

        private void StopObserving()
        {
            ReturnHome(false);
            if (!_observing) return;
            _observing = false;
            BindingOperations.ClearBinding(text, ObservedTextProperty);
            BindingOperations.ClearBinding(text, ObservedStrengthProperty);
            if (_viewport is not null)
            {
                _viewport.SizeChanged -= Viewport_SizeChanged;
                _viewport.IsVisibleChanged -= Viewport_VisibilityChanged;
                _viewport = null;
            }
        }

        private bool AllowsMotion => MotionPolicy.ResolveCurrent().UseDecorativeEffects &&
            GlassControlMotion.GetMotionStrength(text) >= 0.4;

        private void ScheduleReveal()
        {
            if (!AllowsMotion || _viewport is null || !text.IsVisible || _expanded ||
                !(GetAutoScroll(text) || text.IsMouseOver)) return;
            _delay.Stop();
            _delay.Interval = TimeSpan.FromMilliseconds(GetAutoScroll(text) ? (GetLyricTiming(text) ? 120 : 1000) : 560);
            _delay.Start();
        }

        private void MouseEnter(object sender, MouseEventArgs e) => ScheduleReveal();
        private void MouseLeave(object sender, MouseEventArgs e)
        {
            if (!GetAutoScroll(text)) ReturnHome(AllowsMotion);
        }
        internal void TextChanged()
        {
            if (!_observing) return;
            ReturnHome(false);
            ScheduleReveal();
        }
        internal void MotionChanged()
        {
            if (!_observing) return;
            if (!AllowsMotion) ReturnHome(false); else ScheduleReveal();
        }
        private void Viewport_SizeChanged(object sender, SizeChangedEventArgs e) { ReturnHome(false); ScheduleReveal(); }
        private void Viewport_VisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (!text.IsVisible) ReturnHome(false); else ScheduleReveal();
        }

        private void Delay_Tick(object? sender, EventArgs e)
        {
            _delay.Stop();
            if ((!GetAutoScroll(text) && !text.IsMouseOver) || !AllowsMotion || _viewport is null || !text.IsVisible) return;
            RevealTitle();
        }

        // Native QA invokes the same reveal path without synthesizing pointer input.
        private void RevealTitle()
        {
            if (_viewport is null) return;
            var typeface = new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch);
            var formatted = new FormattedText(text.Text ?? string.Empty, Translations.ActiveCulture,
                text.FlowDirection, typeface, text.FontSize, text.Foreground ?? Brushes.White,
                VisualTreeHelper.GetDpi(text).PixelsPerDip);
            double naturalWidth = Math.Ceiling(formatted.WidthIncludingTrailingWhitespace + Math.Max(0, formatted.OverhangTrailing) + 2);
            var (overflow, travel) = ResolveAutomaticTravel(naturalWidth, _viewport.ActualWidth, GetLyricTiming(text)); if (overflow <= 0) return;

            if (!_expanded)
            {
                _originalTransform = text.RenderTransform;
                _originalTrimming = text.TextTrimming;
                _originalAlignment = text.HorizontalAlignment;
                _originalWidth = text.Width;
                _originalToolTipEnabled = ToolTipService.GetIsEnabled(text);
                _translation = new TranslateTransform();
                var transforms = new TransformGroup();
                if (_originalTransform is not null) transforms.Children.Add(_originalTransform);
                transforms.Children.Add(_translation);
                text.SetCurrentValue(UIElement.RenderTransformProperty, transforms);
                _expanded = true;
            }

            text.SetCurrentValue(TextBlock.TextTrimmingProperty, TextTrimming.None);
            text.SetCurrentValue(ToolTipService.IsEnabledProperty, false);
            text.SetCurrentValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            text.SetCurrentValue(FrameworkElement.WidthProperty, naturalWidth);
            long version = ++_version;
            double current = _translation!.X;
            _translation.BeginAnimation(TranslateTransform.XProperty, null);
            _translation.X = current;
            if (GetAutoScroll(text))
            {
                var host = _viewport as Canvas;
                double origin = Canvas.GetLeft(text);
                if (!double.IsFinite(origin)) origin = 0;
                // When the duplicate occupies the original's starting point, resetting
                // the animation swaps two pixel-identical titles. There is no return sweep.
                double period = host is null ? overflow : naturalWidth + Math.Clamp(_viewport.ActualWidth * .09, 22, 42);
                if (host is not null)
                {
                    if (_loopCopy is null)
                    {
                        var copy = new TitleLoopCopy {
                            IsHitTestVisible = false, Focusable = false,
                            TextTrimming = TextTrimming.None, TextWrapping = TextWrapping.NoWrap
                        };
                        foreach (var property in new[] { TextBlock.TextProperty, TextBlock.FontFamilyProperty,
                                     TextBlock.FontSizeProperty, TextBlock.FontStretchProperty, TextBlock.FontWeightProperty,
                                     TextBlock.FontStyleProperty, TextBlock.ForegroundProperty, TextBlock.LanguageProperty,
                                     TextBlock.FlowDirectionProperty, UIElement.OpacityProperty, FrameworkElement.MarginProperty })
                            BindingOperations.SetBinding(copy, property, new Binding { Source = text, Path = new PropertyPath(property) });
                        _loopCopy = copy;
                        host.Children.Insert(host.Children.IndexOf(text)+1, copy);
                    }
                    _loopCopy.Width = naturalWidth;
                    _loopCopy.RenderTransform = text.RenderTransform;
                    Canvas.SetLeft(_loopCopy, origin + period);
                    double top = Canvas.GetTop(text);
                    if (double.IsFinite(top)) Canvas.SetTop(_loopCopy, top);
                }
                _translation.BeginAnimation(TranslateTransform.XProperty, CreateTitleLoop(period, 28));
                return;

            }
            // A single, constant-speed hover reveal for callers without AutoScroll.
            var reveal = new DoubleAnimation(current, -overflow, TimeSpan.FromSeconds(Math.Max(0.5, (overflow + current) / 28)))
            { FillBehavior = FillBehavior.Stop };
            reveal.Completed += (_, _) =>
            {
                if (version != _version || _translation is null) return;
                _translation.X = -overflow;
                _translation.BeginAnimation(TranslateTransform.XProperty, null);
            };
            _translation.BeginAnimation(TranslateTransform.XProperty, reveal);
        }

        private void ReturnHome(bool animate)
        {
            _delay.Stop();
            long version = ++_version;
            if (!_expanded || _translation is null) return;
            double current = _translation.X;
            _translation.BeginAnimation(TranslateTransform.XProperty, null);
            _translation.X = current;
            if (!animate || !text.IsLoaded || Math.Abs(current) < 0.01)
            {
                Restore();
                return;
            }
            var returnAnimation = new DoubleAnimation(current, 0, TimeSpan.FromMilliseconds(180))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                FillBehavior = FillBehavior.Stop
            };
            returnAnimation.Completed += (_, _) =>
            {
                if (version == _version) Restore();
            };
            _translation.BeginAnimation(TranslateTransform.XProperty, returnAnimation);
        }

        private void Restore()
        {
            if (!_expanded) return;
            _translation?.BeginAnimation(TranslateTransform.XProperty, null);
            text.SetCurrentValue(UIElement.RenderTransformProperty, _originalTransform ?? Transform.Identity);
            text.SetCurrentValue(FrameworkElement.WidthProperty, _originalWidth);
            text.SetCurrentValue(FrameworkElement.HorizontalAlignmentProperty, _originalAlignment);
            text.SetCurrentValue(TextBlock.TextTrimmingProperty, _originalTrimming);
            text.SetCurrentValue(ToolTipService.IsEnabledProperty, _originalToolTipEnabled);
            if (_loopCopy is { Parent: Canvas host }) host.Children.Remove(_loopCopy);
            _loopCopy = null;
            _translation = null;
            _expanded = false;
        }
    }
}
