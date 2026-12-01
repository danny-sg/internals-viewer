using Microsoft.UI.Xaml.Media.Animation;

namespace InternalsViewer.UI.App.Controls.Query.Plan;

internal sealed class PlanHighlight
{
    public PlanHighlight(params UIElement[] elements)
    {
        Elements = elements;

        SetOpacity(0);

        foreach (var element in elements)
        {
            Fader.Children.Add(CreateFade(element));
        }
    }

    private UIElement[] Elements { get; }

    private Storyboard Fader { get; } = new();

    private HighlightFade Timing { get; } = new();

    public void Light()
    {
        Fader.Stop();

        SetOpacity(1);

        Timing.Light(Environment.TickCount64);
    }

    public void Fade()
    {
        if (!Timing.IsLit)
        {
            return;
        }

        Timing.Fade(Environment.TickCount64);

        Fader.Stop();

        SetOpacity(0);

        if (!Timing.IsFadeVisible)
        {
            return;
        }

        foreach (var animation in Fader.Children)
        {
            animation.Duration = new Duration(Timing.Duration);
        }

        Fader.Begin();
    }

    public void Stop() => Fader.Stop();

    private static DoubleAnimation CreateFade(UIElement target)
    {
        var animation = new DoubleAnimation
        {
            From = 1,
            To = 0,
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
        };

        Storyboard.SetTarget(animation, target);

        Storyboard.SetTargetProperty(animation, nameof(UIElement.Opacity));

        return animation;
    }

    private void SetOpacity(double opacity)
    {
        foreach (var element in Elements)
        {
            element.Opacity = opacity;
        }
    }
}
