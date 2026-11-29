// Ball Sort haptics: UIKit feedback generators (Taptic Engine), called from BallSort.Haptics (IosHaptics).
// Styles: 0 light (taps), 1 medium (completion accent), 2 soft (completion pulses). Intensity 0..1 (iOS 13+).
// Generators are created once and kept; works with and without ARC.
#import <UIKit/UIKit.h>

static UIImpactFeedbackGenerator *ballSortGenerators[3];

static UIImpactFeedbackGenerator *BallSortGenerator(int style)
{
    if (style < 0 || style > 2) style = 0;
    if (ballSortGenerators[style] == nil)
    {
        UIImpactFeedbackStyle native = UIImpactFeedbackStyleLight;
        if (style == 1) native = UIImpactFeedbackStyleMedium;
        if (style == 2)
        {
            if (@available(iOS 13.0, *)) native = UIImpactFeedbackStyleSoft;
            else native = UIImpactFeedbackStyleLight;
        }
        ballSortGenerators[style] = [[UIImpactFeedbackGenerator alloc] initWithStyle:native];
    }
    return ballSortGenerators[style];
}

extern "C"
{
    int BallSortHaptics_IsSupported()
    {
        if (@available(iOS 10.0, *)) return 1;
        return 0;
    }

    void BallSortHaptics_Impact(int style, float intensity)
    {
        if (@available(iOS 10.0, *))
        {
            UIImpactFeedbackGenerator *generator = BallSortGenerator(style);
            if (@available(iOS 13.0, *))
            {
                CGFloat value = intensity < 0.0f ? 0.0f : (intensity > 1.0f ? 1.0f : intensity);
                [generator impactOccurredWithIntensity:value];
            }
            else
            {
                [generator impactOccurred];
            }
            [generator prepare]; // keeps the next tap responsive
        }
    }
}
