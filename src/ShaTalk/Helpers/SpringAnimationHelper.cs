using System;
using System.Numerics;
using System.Threading.Tasks;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;

namespace ShaTalk.Helpers;

public static class SpringAnimationHelper
{
    public static void AnimateOpenFromBottom(UIElement element, bool enabled, float slideOffsetY = 42f)
    {
        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        var visual = ElementCompositionPreview.GetElementVisual(element);

        if (!enabled)
        {
            visual.Opacity = 1f;
            visual.Scale = Vector3.One;
            visual.Properties.InsertVector3("Translation", Vector3.Zero);
            return;
        }

        var compositor = visual.Compositor;
        visual.Opacity = 0f;
        visual.Scale = new Vector3(0.97f, 0.97f, 1f);
        visual.Properties.InsertVector3("Translation", new Vector3(0f, slideOffsetY, 0f));

        var opacityAnim = compositor.CreateScalarKeyFrameAnimation();
        opacityAnim.InsertKeyFrame(1f, 1f);
        opacityAnim.Duration = TimeSpan.FromMilliseconds(210);

        var scaleSpring = compositor.CreateSpringVector3Animation();
        scaleSpring.FinalValue = Vector3.One;
        scaleSpring.DampingRatio = 0.80f;
        scaleSpring.Period = TimeSpan.FromMilliseconds(44);

        var translateSpring = compositor.CreateSpringVector3Animation();
        translateSpring.FinalValue = Vector3.Zero;
        translateSpring.DampingRatio = 0.82f;
        translateSpring.Period = TimeSpan.FromMilliseconds(46);

        visual.StartAnimation("Opacity", opacityAnim);
        visual.StartAnimation("Scale", scaleSpring);
        visual.StartAnimation("Translation", translateSpring);
    }

    public static async Task AnimateCloseToBottomAsync(UIElement element, bool enabled, float slideOffsetY = 38f)
    {
        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        var visual = ElementCompositionPreview.GetElementVisual(element);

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
        opacityAnim.Duration = TimeSpan.FromMilliseconds(160);

        var scaleAnim = compositor.CreateVector3KeyFrameAnimation();
        scaleAnim.InsertKeyFrame(1f, new Vector3(0.97f, 0.97f, 1f), easing);
        scaleAnim.Duration = TimeSpan.FromMilliseconds(160);

        var translateAnim = compositor.CreateVector3KeyFrameAnimation();
        translateAnim.InsertKeyFrame(1f, new Vector3(0f, slideOffsetY, 0f), easing);
        translateAnim.Duration = TimeSpan.FromMilliseconds(160);

        visual.StartAnimation("Opacity", opacityAnim);
        visual.StartAnimation("Scale", scaleAnim);
        visual.StartAnimation("Translation", translateAnim);

        await Task.Delay(170);

        visual.Opacity = 1f;
        visual.Scale = Vector3.One;
        visual.Properties.InsertVector3("Translation", Vector3.Zero);
    }

    public static void AnimateFadeScaleIn(UIElement element, bool enabled)
    {
        if (!enabled) return;

        var visual = ElementCompositionPreview.GetElementVisual(element);
        var compositor = visual.Compositor;

        visual.Opacity = 0f;
        visual.Scale = new Vector3(0.975f, 0.975f, 1f);

        var opacityAnim = compositor.CreateScalarKeyFrameAnimation();
        opacityAnim.InsertKeyFrame(1f, 1f);
        opacityAnim.Duration = TimeSpan.FromMilliseconds(175);

        var scaleSpring = compositor.CreateSpringVector3Animation();
        scaleSpring.FinalValue = Vector3.One;
        scaleSpring.DampingRatio = 0.78f;
        scaleSpring.Period = TimeSpan.FromMilliseconds(40);

        visual.StartAnimation("Opacity", opacityAnim);
        visual.StartAnimation("Scale", scaleSpring);
    }
}
