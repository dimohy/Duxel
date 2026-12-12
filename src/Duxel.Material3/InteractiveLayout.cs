using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private const float DefaultInteractiveLayoutSize = 48;

    private static float InteractiveLayoutSize(UiControlContext context, float configured = DefaultInteractiveLayoutSize)
        => configured == DefaultInteractiveLayoutSize ? context.Immediate.MinimumInteractiveLayoutSize ?? configured : configured;

    private readonly struct InteractiveBoxLayout : IUiContainerLayout
    {
        public static bool CanRetainMeasurement => true;

        public static UiContainerLayoutResult Measure(UiControlContext context, UiWidget child,
            UiContainerOptions options, UiBoxConstraints constraints)
        {
            if (!options.Constraints.HasValue)
                return UiBoxContainerLayout.Measure(context, child, options, constraints);
            var minimum = InteractiveLayoutSize(context);
            var layout = UiBoxContainerLayout.Measure(context, child,
                options with { Constraints = new(minimum, float.PositiveInfinity, minimum, float.PositiveInfinity) }, constraints);
            return UiBoxContainerLayout.CenterInMinimumTarget(layout, options.Padding, new(minimum, minimum));
        }
    }
}
