using System.Numerics;
using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private struct MaterialColorInterpolation
    {
        private UiColor _from, _to;
        private Vector4 _fromLab, _toLab;

        internal UiColor Sample(UiColor from, UiColor to, float progress)
        {
            if (progress <= 0 || from == to)
                return from;
            if (progress >= 1)
                return to;
            if (_from != from || _to != to)
            {
                (_from, _to) = (from, to);
                (_fromLab, _toLab) = (ToOklab(from), ToOklab(to));
            }
            return FromOklab(Vector4.Lerp(_fromLab, _toLab, progress));
        }
    }

    private struct MaterialColorTransition
    {
        private Vector4 _position, _velocity, _target;
        private UiColor _color;
        private double _time;

        internal MaterialColorTransition(UiColor initial, double time)
        {
            _position = _target = ToOklab(initial);
            _color = initial;
            _time = time;
        }

        internal bool Settled => _position == _target && _velocity == Vector4.Zero;

        internal UiColor Advance(double time, UiColor target, Material3SpringSpec spring, bool snap = false)
        {
            if (target == _color && Settled)
                return target;
            if (snap || time < _time)
            {
                this = new(target, time);
                return target;
            }

            if (!Settled && time > _time)
            {
                var seconds = time - _time;
                var offset = _position - _target;
                if (spring.DampingRatio == 1)
                {
                    var rate = MathF.Sqrt((float)spring.Stiffness);
                    var elapsed = (float)seconds;
                    var slope = _velocity + rate * offset;
                    var attenuation = MathF.Exp(-rate * elapsed);
                    _position = _target + attenuation * (offset + elapsed * slope);
                    _velocity = attenuation * (_velocity - (rate * elapsed) * slope);
                }
                else
                {
                    // The spring is linear. Two samples give the common coefficients for all color channels.
                    var curve = spring.Curve;
                    var fromOffset = curve.Sample(1, 0, seconds);
                    var fromVelocity = curve.Sample(0, 1, seconds);
                    _position = _target + (float)fromOffset.Position * offset + (float)fromVelocity.Position * _velocity;
                    _velocity = (float)fromOffset.Velocity * offset + (float)fromVelocity.Velocity * _velocity;
                }
            }

            _time = time;
            if (target != _color)
            {
                _color = target;
                _target = ToOklab(target);
            }

            if (Vector4.DistanceSquared(_position, _target) < .000001f && _velocity.LengthSquared() < .0004f)
            {
                _position = _target;
                _velocity = Vector4.Zero;
                return _color;
            }
            return FromOklab(_position);
        }
    }

    private static Vector4 ToOklab(UiColor color)
    {
        var r = Decode((byte)color.Rgba / 255f);
        var g = Decode((byte)(color.Rgba >> 8) / 255f);
        var b = Decode((byte)(color.Rgba >> 16) / 255f);
        var l = MathF.Cbrt(.41222147f * r + .53633254f * g + .05144599f * b);
        var m = MathF.Cbrt(.21190350f * r + .68069955f * g + .10739696f * b);
        var s = MathF.Cbrt(.08830246f * r + .28171884f * g + .62997870f * b);
        return new(.21045426f * l + .79361779f * m - .00407205f * s,
            1.97799850f * l - 2.42859221f * m + .45059371f * s,
            .02590404f * l + .78277177f * m - .80867577f * s, (color.Rgba >> 24) / 255f);
    }

    private static UiColor FromOklab(Vector4 color)
    {
        var l = Cube(color.X + .39633778f * color.Y + .21580376f * color.Z);
        var m = Cube(color.X - .10556135f * color.Y - .06385417f * color.Z);
        var s = Cube(color.X - .08948418f * color.Y - 1.29148555f * color.Z);
        return new(Encode(4.07674166f * l - 3.30771159f * m + .23096993f * s),
            Encode(-1.26843800f * l + 2.60975740f * m - .34131940f * s),
            Encode(-.00419609f * l - .70341861f * m + 1.70761470f * s), Byte(color.W));
    }

    private static float Cube(float value) => value * value * value;
    private static float Decode(float value) => value <= .04045f ? value / 12.92f : MathF.Pow((value + .055f) / 1.055f, 2.4f);
    private static byte Encode(float value) => Byte(value <= .0031308f ? 12.92f * value : 1.055f * MathF.Pow(value, 1f / 2.4f) - .055f);
    private static byte Byte(float value) => (byte)MathF.Round(255 * Math.Clamp(value, 0, 1));
}
