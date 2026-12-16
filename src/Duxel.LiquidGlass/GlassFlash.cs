using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

// The radial light stays at the point of contact, even when a mouse moves.
// A second press adds energy without making a wide flash start small again.
internal struct GlassFlash
{
    private UiSpringMotion _energy, _spread;
    private UiVector2 _point;
    private float _level, _small, _height;
    private double _until;
    private bool _choice, _brief;

    internal void Start(UiRect bounds, UiVector2 point, double time, bool choice = false, bool morph = false, bool brief = false)
    {
        if (_energy.Value < .08f)
            _spread.Reset(0, time);
        _energy.Reset(_energy.Value, time, _energy.Velocity);
        _choice = choice;
        _brief = brief;
        _height = Math.Max(1, bounds.Height);
        _small = choice ? 0 : 1 - GlassMotion.Smooth((bounds.Width / _height - 2) / .4f);
        _level = Math.Min(Math.Max(_energy.Value, 0) + (choice ? .45f : 1), morph ? 3.5f : 3);
        _point = point;
        _until = time + (brief ? .05 : morph ? .5 : .2);
    }

    internal GlassLight Sample(in GlassMotion motion, bool held, float intensity = 0,
        UiRect? panel = null, float travel = 0, bool opening = false, bool halo = false, UiRect? backTo = null)
    {
        if (motion.Reduced)
        {
            this = default;
            return default;
        }
        if (_level == 0)
            return new(_point, intensity);

        bool cover = opening && !_choice;
        bool lit = cover ? travel < .1f + .4f * _small : held || motion.Now < _until;
        if (!held && !cover && lit)
            motion.Again();
        float rise = _brief ? 90 : 60 - 36 * _small;
        float energy = motion.Spring(ref _energy, lit ? _level : 0, lit ? rise : cover ? 10 : _brief ? 11 : 5.5f, 1);
        if (!lit && energy < .004f)
        {
            this = default;
            return default;
        }
        float spread = Math.Clamp(motion.Spring(ref _spread, 1, _brief ? 10 : 5, 1), 0, 1);
        float reach = _height * (_choice ? 1.6f + 1.2f * spread :
            1.65f - .95f * _small + (3 - 2.3f * _small) * spread);
        var origin = _point;
        float spill = halo ? .35f : 0;
        if (!_choice && panel is { } area)
        {
            float blend = GlassMotion.Smooth(travel);
            origin = GlassWidget.Between(origin, Mid(area), blend);
            reach += blend * Math.Max(0, .9f * MathF.Sqrt(area.Width * area.Width + area.Height * area.Height) - reach);
            spill = .35f * blend;
        }
        if (_choice && backTo is { } trigger)
        {
            float home = 1 - GlassMotion.Smooth(travel);
            origin = GlassWidget.Between(origin, Mid(trigger), home);
            reach -= home * Math.Max(0, reach - trigger.Height);
        }
        return new(origin, intensity, energy * 3.55f, reach, spill);
    }
}
