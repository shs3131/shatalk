using System;
using System.Numerics;
using System.Threading.Tasks;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;

namespace ShaTalk.Helpers;

public static class SpringAnimationHelper
{
    private static void EnsureCenterPoint(UIElement element, Visual visual)
    {
        Vector2 actual = element.ActualSize;
        float w = actual.X > 1f ? actual.X : (element is FrameworkElement fe && fe.ActualWidth > 1 ? (float)fe.ActualWidth : 440f);
        float h = actual.Y > 1f ? actual.Y : (element is FrameworkElement fe2 && fe2.ActualHeight > 1 ? (float)fe2.ActualHeight : 600f);
        visual.CenterPoint = new Vector3(w * 0.5f, h * 0.5f, 0f);
    }

    public static void AnimateOpenFromBottom(UIElement element, bool enabled, float slideOffsetY = 44f)
    {
        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        var visual = ElementCompositionPreview.GetElementVisual(element);
        EnsureCenterPoint(element, visual);

        if (!enabled)
        {
            visual.Opacity = 1f;
            visual.Scale = Vector3.One;
            visual.Properties.InsertVector3("Translation", Vector3.Zero);
            return;
        }

        var compositor = visual.Compositor;
        var opacityEasing = compositor.CreateCubicBezierEasingFunction(new Vector2(0.16f, 1f), new Vector2(0.3f, 1f));

        visual.Opacity = 0f;
        visual.Scale = new Vector3(0.955f, 0.955f, 1f);
        visual.Properties.InsertVector3("Translation", new Vector3(0f, slideOffsetY, 0f));

        var opacityAnim = compositor.CreateScalarKeyFrameAnimation();
        opacityAnim.InsertKeyFrame(1f, 1f, opacityEasing);
        opacityAnim.Duration = TimeSpan.FromMilliseconds(220);

        var scaleSpring = compositor.CreateSpringVector3Animation();
        scaleSpring.FinalValue = Vector3.One;
        scaleSpring.DampingRatio = 0.78f;
        scaleSpring.Period = TimeSpan.FromMilliseconds(42);

        var translateSpring = compositor.CreateSpringVector3Animation();
        translateSpring.FinalValue = Vector3.Zero;
        translateSpring.DampingRatio = 0.80f;
        translateSpring.Period = TimeSpan.FromMilliseconds(46);

        visual.StartAnimation("Opacity", opacityAnim);
        visual.StartAnimation("Scale", scaleSpring);
        visual.StartAnimation("Translation", translateSpring);
    }

    public static async Task AnimateCloseToBottomAsync(UIElement element, bool enabled, float slideOffsetY = 38f)
    {
        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        var visual = ElementCompositionPreview.GetElementVisual(element);
        EnsureCenterPoint(element, visual);

        if (!enabled)
        {
            visual.Opacity = 1f;
            visual.Scale = Vector3.One;
            visual.Properties.InsertVector3("Translation", Vector3.Zero);
            return;
        }

        var compositor = visual.Compositor;
        var easing = compositor.CreateCubicBezierEasingFunction(new Vector2(0.4f, 0f), new Vector2(0.2f, 1f));

        var opacityAnim = compositor.CreateScalarKeyFrameAnimation();
        opacityAnim.InsertKeyFrame(1f, 0f, easing);
        opacityAnim.Duration = TimeSpan.FromMilliseconds(155);

        var scaleAnim = compositor.CreateVector3KeyFrameAnimation();
        scaleAnim.InsertKeyFrame(1f, new Vector3(0.965f, 0.965f, 1f), easing);
        scaleAnim.Duration = TimeSpan.FromMilliseconds(155);

        var translateAnim = compositor.CreateVector3KeyFrameAnimation();
        translateAnim.InsertKeyFrame(1f, new Vector3(0f, slideOffsetY, 0f), easing);
        translateAnim.Duration = TimeSpan.FromMilliseconds(155);

        visual.StartAnimation("Opacity", opacityAnim);
        visual.StartAnimation("Scale", scaleAnim);
        visual.StartAnimation("Translation", translateAnim);

        await Task.Delay(165);

        visual.Opacity = 1f;
        visual.Scale = Vector3.One;
        visual.Properties.InsertVector3("Translation", Vector3.Zero);
    }

    public static void AnimateFadeScaleIn(UIElement element, bool enabled)
    {
        if (!enabled) return;

        var visual = ElementCompositionPreview.GetElementVisual(element);
        EnsureCenterPoint(element, visual);
        var compositor = visual.Compositor;
        var easing = compositor.CreateCubicBezierEasingFunction(new Vector2(0.16f, 1f), new Vector2(0.3f, 1f));

        visual.Opacity = 0f;
        visual.Scale = new Vector3(0.97f, 0.97f, 1f);

        var opacityAnim = compositor.CreateScalarKeyFrameAnimation();
        opacityAnim.InsertKeyFrame(1f, 1f, easing);
        opacityAnim.Duration = TimeSpan.FromMilliseconds(185);

        var scaleSpring = compositor.CreateSpringVector3Animation();
        scaleSpring.FinalValue = Vector3.One;
        scaleSpring.DampingRatio = 0.78f;
        scaleSpring.Period = TimeSpan.FromMilliseconds(40);

        visual.StartAnimation("Opacity", opacityAnim);
        visual.StartAnimation("Scale", scaleSpring);
    }

    public static void AnimateMessageEnter(UIElement element, bool enabled)
    {
        if (!enabled) return;

        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        var visual = ElementCompositionPreview.GetElementVisual(element);
        EnsureCenterPoint(element, visual);
        var compositor = visual.Compositor;
        var easing = compositor.CreateCubicBezierEasingFunction(new Vector2(0.16f, 1f), new Vector2(0.3f, 1f));

        visual.Opacity = 0f;
        visual.Scale = new Vector3(0.98f, 0.98f, 1f);
        visual.Properties.InsertVector3("Translation", new Vector3(0f, 12f, 0f));

        var opacityAnim = compositor.CreateScalarKeyFrameAnimation();
        opacityAnim.InsertKeyFrame(1f, 1f, easing);
        opacityAnim.Duration = TimeSpan.FromMilliseconds(190);

        var scaleSpring = compositor.CreateSpringVector3Animation();
        scaleSpring.FinalValue = Vector3.One;
        scaleSpring.DampingRatio = 0.80f;
        scaleSpring.Period = TimeSpan.FromMilliseconds(38);

        var translateSpring = compositor.CreateSpringVector3Animation();
        translateSpring.FinalValue = Vector3.Zero;
        translateSpring.DampingRatio = 0.82f;
        translateSpring.Period = TimeSpan.FromMilliseconds(38);

        visual.StartAnimation("Opacity", opacityAnim);
        visual.StartAnimation("Scale", scaleSpring);
        visual.StartAnimation("Translation", translateSpring);
    }

    public static void AnimateSidebarOpen(UIElement element, bool enabled)
    {
        if (!enabled) return;

        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var compositor = visual.Compositor;
        var easing = compositor.CreateCubicBezierEasingFunction(new Vector2(0.16f, 1f), new Vector2(0.3f, 1f));

        visual.Opacity = 0f;
        visual.Properties.InsertVector3("Translation", new Vector3(-22f, 0f, 0f));

        var opacityAnim = compositor.CreateScalarKeyFrameAnimation();
        opacityAnim.InsertKeyFrame(1f, 1f, easing);
        opacityAnim.Duration = TimeSpan.FromMilliseconds(180);

        var translateSpring = compositor.CreateSpringVector3Animation();
        translateSpring.FinalValue = Vector3.Zero;
        translateSpring.DampingRatio = 0.84f;
        translateSpring.Period = TimeSpan.FromMilliseconds(38);

        visual.StartAnimation("Opacity", opacityAnim);
        visual.StartAnimation("Translation", translateSpring);
    }

    public static void AnimateSettingsOpen(UIElement element, bool enabled)
    {
        if (!enabled) return;

        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        var visual = ElementCompositionPreview.GetElementVisual(element);
        EnsureCenterPoint(element, visual);
        var compositor = visual.Compositor;
        var easing = compositor.CreateCubicBezierEasingFunction(new Vector2(0.16f, 1f), new Vector2(0.3f, 1f));

        visual.Opacity = 0f;
        visual.Scale = new Vector3(0.98f, 0.98f, 1f);
        visual.Properties.InsertVector3("Translation", new Vector3(0f, 18f, 0f));

        var opacityAnim = compositor.CreateScalarKeyFrameAnimation();
        opacityAnim.InsertKeyFrame(1f, 1f, easing);
        opacityAnim.Duration = TimeSpan.FromMilliseconds(190);

        var scaleSpring = compositor.CreateSpringVector3Animation();
        scaleSpring.FinalValue = Vector3.One;
        scaleSpring.DampingRatio = 0.80f;
        scaleSpring.Period = TimeSpan.FromMilliseconds(40);

        var translateSpring = compositor.CreateSpringVector3Animation();
        translateSpring.FinalValue = Vector3.Zero;
        translateSpring.DampingRatio = 0.80f;
        translateSpring.Period = TimeSpan.FromMilliseconds(40);

        visual.StartAnimation("Opacity", opacityAnim);
        visual.StartAnimation("Scale", scaleSpring);
        visual.StartAnimation("Translation", translateSpring);
    }
}
