using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace RinKey.UI;

/// <summary>
/// v2.8.4: Lightweight "zoom out from center / zoom back in" window transitions.
/// Uses only RenderTransform (ScaleTransform) + Opacity, so it runs on the WPF composition thread and never touches
/// the keyboard hook thread (typing stays zero-lag while windows animate).
/// A generation counter makes it re-entrancy safe: showing a window while its close animation is still running
/// cancels the pending Hide/Minimize instead of hiding the freshly re-opened window.
/// For opaque windows (AllowsTransparency=False, e.g. MainWindow) the whole HWND is faded through a temporary
/// WS_EX_LAYERED alpha that follows the content opacity, so the window frame zooms/fades together with its content
/// instead of leaving an empty box behind. The layered style is removed as soon as the transition ends.
/// </summary>
public static class WindowZoomAnimator
{
    public const double ClosedScale = 0.93;
    public const int OpenDurationMs = 185;
    public const int CloseDurationMs = 145;

    /// <summary>Disabled in deterministic modes (UI snapshot suite / self-test) so captures are pixel-stable.</summary>
    public static bool Disabled { get; set; }

    private sealed class State
    {
        public int Generation;
        public bool Closing;
        public IntPtr LayeredHwnd;
        public EventHandler? RenderHook;
        public bool AddedLayeredStyle;
    }

    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_LAYERED = 0x00080000;
    private const uint LWA_ALPHA = 0x2;

    [DllImport("user32.dll", EntryPoint = "GetWindowLong")]
    private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLong")]
    private static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

    private const uint RDW_INVALIDATE = 0x0001, RDW_ERASE = 0x0004, RDW_ALLCHILDREN = 0x0080, RDW_FRAME = 0x0400;

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RedrawWindow(IntPtr hWnd, IntPtr lprcUpdate, IntPtr hrgnUpdate, uint flags);

    private static byte ToAlpha(double opacity) => (byte)Math.Clamp(Math.Round(opacity * 255.0), 0, 255);

    /// <summary>Starts whole-window alpha tracking for opaque top-level windows (no-op for transparent windows).</summary>
    private static void BeginWindowFade(FrameworkElement el, State state, double initialOpacity)
    {
        if (state.RenderHook != null) return;
        try
        {
            var window = Window.GetWindow(el);
            if (window == null || window.AllowsTransparency) return;
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;

            int ex = GetWindowLong32(hwnd, GWL_EXSTYLE);
            state.AddedLayeredStyle = (ex & WS_EX_LAYERED) == 0;
            if (state.AddedLayeredStyle) SetWindowLong32(hwnd, GWL_EXSTYLE, ex | WS_EX_LAYERED);
            SetLayeredWindowAttributes(hwnd, 0, ToAlpha(initialOpacity), LWA_ALPHA);

            state.LayeredHwnd = hwnd;
            state.RenderHook = (_, _) => SetLayeredWindowAttributes(hwnd, 0, ToAlpha(el.Opacity), LWA_ALPHA);
            CompositionTarget.Rendering += state.RenderHook;
        }
        catch
        {
            EndWindowFade(state);
        }
    }

    private static void EndWindowFade(State state)
    {
        try
        {
            if (state.RenderHook != null) CompositionTarget.Rendering -= state.RenderHook;
            IntPtr hwnd = state.LayeredHwnd;
            if (hwnd != IntPtr.Zero)
            {
                SetLayeredWindowAttributes(hwnd, 0, 255, LWA_ALPHA);
                if (state.AddedLayeredStyle)
                {
                    int ex = GetWindowLong32(hwnd, GWL_EXSTYLE);
                    SetWindowLong32(hwnd, GWL_EXSTYLE, ex & ~WS_EX_LAYERED);
                    RedrawWindow(hwnd, IntPtr.Zero, IntPtr.Zero, RDW_ERASE | RDW_INVALIDATE | RDW_FRAME | RDW_ALLCHILDREN);
                }
            }
        }
        catch { }
        finally
        {
            state.RenderHook = null;
            state.LayeredHwnd = IntPtr.Zero;
            state.AddedLayeredStyle = false;
        }
    }

    private static readonly ConditionalWeakTable<FrameworkElement, State> States = new();

    private static ScaleTransform EnsureScale(FrameworkElement el, Point origin)
    {
        el.RenderTransformOrigin = origin;
        if (el.RenderTransform is ScaleTransform st && !st.IsFrozen) return st;
        st = new ScaleTransform(1, 1);
        el.RenderTransform = st;
        return st;
    }

    public static bool IsClosing(FrameworkElement el) => States.TryGetValue(el, out var s) && s.Closing;

    private static DoubleAnimationUsingKeyFrames BuildFluidSplineAnim(double from, double to, int durationMs, FillBehavior fill)
    {
        var anim = new DoubleAnimationUsingKeyFrames { FillBehavior = fill };
        anim.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        anim.KeyFrames.Add(new SplineDoubleKeyFrame(to, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs)), new KeySpline(0.22, 1.0, 0.36, 1.0)));
        return anim;
    }

    /// <summary>Zoom-in + fade-in (window open / restore) using Liquid Glass cubic-bezier(0.22, 1, 0.36, 1).</summary>
    public static void ZoomIn(FrameworkElement? el, Point? origin = null, double fromScale = ClosedScale, int durationMs = OpenDurationMs)
    {
        if (el == null) return;
        var state = States.GetOrCreateValue(el);
        state.Generation++;
        state.Closing = false;

        var st = EnsureScale(el, origin ?? new Point(0.5, 0.5));
        if (Disabled)
        {
            ResetVisual(el, st);
            EndWindowFade(state);
            return;
        }

        int gen = state.Generation;
        var scaleAnim = BuildFluidSplineAnim(fromScale, 1.0, durationMs, FillBehavior.Stop);
        var fadeAnim = BuildFluidSplineAnim(0.0, 1.0, durationMs, FillBehavior.Stop);
        fadeAnim.Completed += (_, _) =>
        {
            if (States.TryGetValue(el, out var s) && s.Generation == gen) EndWindowFade(s);
        };
        BeginWindowFade(el, state, 0.0);

        st.ScaleX = 1.0;
        st.ScaleY = 1.0;
        el.Opacity = 1.0;
        st.BeginAnimation(ScaleTransform.ScaleXProperty, scaleAnim);
        st.BeginAnimation(ScaleTransform.ScaleYProperty, scaleAnim);
        el.BeginAnimation(UIElement.OpacityProperty, fadeAnim);
    }

    /// <summary>Zoom-out + fade-out using Liquid Glass spring curve, then runs <paramref name="onCompleted"/> once.</summary>
    public static void ZoomOut(FrameworkElement? el, Action onCompleted, Point? origin = null, double toScale = ClosedScale, int durationMs = CloseDurationMs)
    {
        if (el == null) { onCompleted(); return; }
        var state = States.GetOrCreateValue(el);
        if (state.Closing) return;
        var st = EnsureScale(el, origin ?? new Point(0.5, 0.5));

        if (Disabled || !el.IsVisible)
        {
            state.Generation++;
            ResetVisual(el, st);
            EndWindowFade(state);
            onCompleted();
            return;
        }

        state.Closing = true;
        int gen = ++state.Generation;

        double curScale = st.ScaleX;
        double curOpacity = el.Opacity;
        var scaleAnim = BuildFluidSplineAnim(curScale, toScale, durationMs, FillBehavior.HoldEnd);
        var fadeAnim = BuildFluidSplineAnim(curOpacity, 0.0, durationMs, FillBehavior.HoldEnd);

        fadeAnim.Completed += (_, _) =>
        {
            if (!States.TryGetValue(el, out var s) || s.Generation != gen) return;
            s.Closing = false;
            try { onCompleted(); }
            finally
            {
                ResetVisual(el, st);
                EndWindowFade(s);
            }
        };
        BeginWindowFade(el, state, curOpacity);

        st.BeginAnimation(ScaleTransform.ScaleXProperty, scaleAnim);
        st.BeginAnimation(ScaleTransform.ScaleYProperty, scaleAnim);
        el.BeginAnimation(UIElement.OpacityProperty, fadeAnim);
    }

    /// <summary>Snappy 160ms GPU-composited tab entrance (cubic-bezier(0.22, 1, 0.36, 1)). Zero impact in snapshot mode.</summary>
    public static void AnimatePanelEntrance(UIElement? panel)
    {
        if (panel == null || Disabled) return;
        if (panel.RenderTransform is not TranslateTransform tt || tt.IsFrozen)
        {
            tt = new TranslateTransform(0, 0);
            panel.RenderTransform = tt;
        }
        tt.Y = 0;
        panel.Opacity = 1.0;
        var slideAnim = BuildFluidSplineAnim(7.0, 0.0, 165, FillBehavior.Stop);
        var fadeAnim = BuildFluidSplineAnim(0.62, 1.0, 165, FillBehavior.Stop);
        tt.BeginAnimation(TranslateTransform.YProperty, slideAnim);
        panel.BeginAnimation(UIElement.OpacityProperty, fadeAnim);
    }

    /// <summary>Freezes a deterministic intermediate frame (used by the UI snapshot suite to document the effect).</summary>
    public static void ApplyFrame(FrameworkElement el, double scale, double opacity, Point? origin = null)
    {
        var st = EnsureScale(el, origin ?? new Point(0.5, 0.5));
        st.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        st.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        el.BeginAnimation(UIElement.OpacityProperty, null);
        st.ScaleX = scale;
        st.ScaleY = scale;
        el.Opacity = opacity;
    }

    /// <summary>Cancels any running open/close animation (pending Hide callbacks are dropped) and restores 100% scale/opacity.</summary>
    public static void Reset(FrameworkElement? el)
    {
        if (el == null) return;
        if (States.TryGetValue(el, out var s))
        {
            s.Generation++;
            s.Closing = false;
            EndWindowFade(s);
        }
        ResetVisual(el, EnsureScale(el, el.RenderTransformOrigin));
    }

    private static void ResetVisual(FrameworkElement el, ScaleTransform st)
    {
        st.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        st.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        el.BeginAnimation(UIElement.OpacityProperty, null);
        st.ScaleX = 1.0;
        st.ScaleY = 1.0;
        el.Opacity = 1.0;
    }
}
