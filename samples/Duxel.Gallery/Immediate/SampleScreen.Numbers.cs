using System;
using Duxel.Core;
using static ImmediateSampleSection;

public sealed partial class SampleScreen
{
    private void AddNumbers()
    {
        const string input = "Numeric input", sliders = "Sliders", drag = "Drag to edit";
        {
            int x = 12, y = 25, z = 50, w = 75;
            Add(input, "InputInt InputInt2 InputInt3 InputInt4", Define("Integer input", ui =>
            {
                float width = ui.GetContentRegionAvail().X;
                float label = ui.CalcTextSize("4 W").X + 2 * ui.GetItemSpacing().X;
                int columns = width >= 4 * (label + 90) ? 4 : 2;
                ui.SetNextItemWidth(Math.Clamp(width - label, 90, 224));
                ui.InputInt("1", ref x);
                ui.PushItemWidth(Math.Clamp(width / columns - label, 90, 224));
                ui.InputInt2("2", ref x, ref y);
                ui.InputInt3("3", ref x, ref y, ref z);
                ui.InputInt4("4", ref x, ref y, ref z, ref w);
                ui.PopItemWidth();
                ui.TextWrapped($"X {x:0.###}    Y {y:0.###}    Z {z:0.###}    W {w:0.###}");
            }, () => (x, y, z, w), () =>
                $"int x = {Integer(x)}, y = {Integer(y)}, z = {Integer(z)}, w = {Integer(w)};"));
        }
        {
            float x = .125f, y = .25f, z = .5f, w = .75f;
            Add(input, "InputFloat InputFloat2 InputFloat3 InputFloat4", Define("Float input", ui =>
            {
                float width = ui.GetContentRegionAvail().X;
                float label = ui.CalcTextSize("4 W").X + 2 * ui.GetItemSpacing().X;
                int columns = width >= 4 * (label + 90) ? 4 : 2;
                ui.SetNextItemWidth(Math.Clamp(width - label, 90, 224));
                ui.InputFloat("1", ref x);
                ui.PushItemWidth(Math.Clamp(width / columns - label, 90, 224));
                ui.InputFloat2("2", ref x, ref y);
                ui.InputFloat3("3", ref x, ref y, ref z);
                ui.InputFloat4("4", ref x, ref y, ref z, ref w);
                ui.PopItemWidth();
                ui.TextWrapped($"X {x:0.###}    Y {y:0.###}    Z {z:0.###}    W {w:0.###}");
            }, () => (x, y, z, w), () =>
                $"float x = {Number(x)}, y = {Number(y)}, z = {Number(z)}, w = {Number(w)};"));
        }
        {
            double x = .125d, y = .25d, z = .5d, w = .75d;
            Add(input, "InputDouble InputDouble2 InputDouble3 InputDouble4", Define("Double input", ui =>
            {
                float width = ui.GetContentRegionAvail().X;
                float label = ui.CalcTextSize("4 W").X + 2 * ui.GetItemSpacing().X;
                int columns = width >= 4 * (label + 90) ? 4 : 2;
                ui.SetNextItemWidth(Math.Clamp(width - label, 90, 224));
                ui.InputDouble("1", ref x);
                ui.PushItemWidth(Math.Clamp(width / columns - label, 90, 224));
                ui.InputDouble2("2", ref x, ref y);
                ui.InputDouble3("3", ref x, ref y, ref z);
                ui.InputDouble4("4", ref x, ref y, ref z, ref w);
                ui.PopItemWidth();
                ui.TextWrapped($"X {x:0.###}    Y {y:0.###}    Z {z:0.###}    W {w:0.###}");
            }, () => (x, y, z, w), () =>
                $"double x = {Number(x)}, y = {Number(y)}, z = {Number(z)}, w = {Number(w)};"));
        }
        {
            int[] integers = [1, 2];
            float[] singles = [3.5f, 4.5f];
            double[] doubles = [5.75d, 6.75d];
            Add(input, "InputScalar InputScalarN", Define("Input scalars", ui =>
            {
                ui.PushItemWidth(Math.Clamp(ui.GetContentRegionAvail().X / 2 - 55, 90, 168));
                ui.InputScalar("int", ref integers[0]);
                ui.InputScalar("float", ref singles[0]);
                ui.InputScalar("double", ref doubles[0]);
                ui.InputScalarN("I", integers);
                ui.InputScalarN("F", singles);
                ui.InputScalarN("D", doubles);
                ui.PopItemWidth();
            }, () => (integers[0], integers[1], singles[0], singles[1], doubles[0], doubles[1]), () =>
                $"int[] integers = {ImmediateSampleSection.Array(integers, Integer)};\n" +
                $"float[] singles = {ImmediateSampleSection.Array(singles, Number)};\n" +
                $"double[] doubles = {ImmediateSampleSection.Array(doubles, Number)};"));
        }
        {
            float x = .125f, y = .25f, z = .5f, w = .75f;
            Add(sliders, "SliderFloat SliderFloat2 SliderFloat3 SliderFloat4", Define("Float sliders", ui =>
            {
                float width = ui.GetContentRegionAvail().X;
                float label = ui.CalcTextSize("4 W").X + 2 * ui.GetItemSpacing().X;
                int columns = width >= 4 * (label + 90) ? 4 : 2;
                ui.SetNextItemWidth(Math.Clamp(width - label, 90, 224));
                ui.SliderFloat("1", ref x, 0, 1);
                ui.PushItemWidth(Math.Clamp(width / columns - label, 90, 224));
                ui.SliderFloat2("2", ref x, ref y, 0, 1);
                ui.SliderFloat3("3", ref x, ref y, ref z, 0, 1);
                ui.SliderFloat4("4", ref x, ref y, ref z, ref w, 0, 1);
                ui.PopItemWidth();
                ui.TextWrapped($"X {x:0.###}    Y {y:0.###}    Z {z:0.###}    W {w:0.###}");
            }, () => (x, y, z, w), () =>
                $"float x = {Number(x)}, y = {Number(y)}, z = {Number(z)}, w = {Number(w)};"));
        }
        {
            int x = 12, y = 25, z = 50, w = 75;
            Add(sliders, "SliderInt SliderInt2 SliderInt3 SliderInt4", Define("Integer sliders", ui =>
            {
                float width = ui.GetContentRegionAvail().X;
                float label = ui.CalcTextSize("4 W").X + 2 * ui.GetItemSpacing().X;
                int columns = width >= 4 * (label + 90) ? 4 : 2;
                ui.SetNextItemWidth(Math.Clamp(width - label, 90, 224));
                ui.SliderInt("1", ref x, 0, 100);
                ui.PushItemWidth(Math.Clamp(width / columns - label, 90, 224));
                ui.SliderInt2("2", ref x, ref y, 0, 100);
                ui.SliderInt3("3", ref x, ref y, ref z, 0, 100);
                ui.SliderInt4("4", ref x, ref y, ref z, ref w, 0, 100);
                ui.PopItemWidth();
                ui.TextWrapped($"X {x:0.###}    Y {y:0.###}    Z {z:0.###}    W {w:0.###}");
            }, () => (x, y, z, w), () =>
                $"int x = {Integer(x)}, y = {Integer(y)}, z = {Integer(z)}, w = {Integer(w)};"));
        }
        {
            int[] integers = [1, 2];
            float[] singles = [3.5f, 4.5f];
            double[] doubles = [5.75d, 6.75d];
            Add(sliders, "SliderScalar SliderScalarN", Define("Slider scalars", ui =>
            {
                ui.PushItemWidth(Math.Clamp(ui.GetContentRegionAvail().X / 2 - 55, 90, 168));
                ui.SliderScalar("int", ref integers[0], 0, 10);
                ui.SliderScalar("float", ref singles[0], 0, 10);
                ui.SliderScalar("double", ref doubles[0], 0, 10);
                ui.SliderScalarN("I", integers, 0, 10);
                ui.SliderScalarN("F", singles, 0, 10);
                ui.SliderScalarN("D", doubles, 0, 10);
                ui.PopItemWidth();
            }, () => (integers[0], integers[1], singles[0], singles[1], doubles[0], doubles[1]), () =>
                $"int[] integers = {ImmediateSampleSection.Array(integers, Integer)};\n" +
                $"float[] singles = {ImmediateSampleSection.Array(singles, Number)};\n" +
                $"double[] doubles = {ImmediateSampleSection.Array(doubles, Number)};"));
        }
        {
            float angle = .5f, level = .55f, gain = .25f;
            int steps = 3, count = 6;
            Add(sliders, "SliderAngle VSliderFloat VSliderInt VSliderScalar", Define("Angle and vertical sliders", ui =>
            {
                ui.SetNextItemWidth(Math.Min(260, ui.GetContentRegionAvail().X - 74));
                ui.SliderAngle("Angle", ref angle, -180, 180);
                ui.Value("rad", angle, "0.000");
                var size = new UiVector2(Math.Clamp(ui.GetContentRegionAvail().X / 4 - ui.GetItemSpacing().X, 60, 86), 110);
                ui.VSliderFloat("VSliderFloat", size, ref level, 0, 1);
                ui.SameLine();
                ui.VSliderInt("VSliderInt", size, ref steps, 0, 10);
                ui.SameLine();
                ui.VSliderScalar("Gain", size, ref gain, 0, 1);
                ui.SameLine();
                ui.VSliderScalar("Count", size, ref count, 0, 10);
                ui.TextWrapped($"{level:0.00}     {steps}     {gain:0.00}     {count}");
            }, () => (angle, level, gain, steps, count), () =>
                $"float angle = {Number(angle)}, level = {Number(level)}, gain = {Number(gain)};\n" +
                $"int steps = {steps}, count = {count};"));
        }
        {
            float x = .125f, y = .25f, z = .5f, w = .75f;
            Add(drag, "DragFloat DragFloat2 DragFloat3 DragFloat4", Define("Float drag", ui =>
            {
                float width = ui.GetContentRegionAvail().X;
                float label = ui.CalcTextSize("4 W").X + 2 * ui.GetItemSpacing().X;
                int columns = width >= 4 * (label + 90) ? 4 : 2;
                ui.SetNextItemWidth(Math.Clamp(width - label, 90, 224));
                ui.DragFloat("1", ref x, .01f, 0, 1);
                ui.PushItemWidth(Math.Clamp(width / columns - label, 90, 224));
                ui.DragFloat2("2", ref x, ref y, .01f, 0, 1);
                ui.DragFloat3("3", ref x, ref y, ref z, .01f, 0, 1);
                ui.DragFloat4("4", ref x, ref y, ref z, ref w, .01f, 0, 1);
                ui.PopItemWidth();
                ui.TextWrapped($"X {x:0.###}    Y {y:0.###}    Z {z:0.###}    W {w:0.###}");
            }, () => (x, y, z, w), () =>
                $"float x = {Number(x)}, y = {Number(y)}, z = {Number(z)}, w = {Number(w)};"));
        }
        {
            int x = 12, y = 25, z = 50, w = 75;
            Add(drag, "DragInt DragInt2 DragInt3 DragInt4", Define("Integer drag", ui =>
            {
                float width = ui.GetContentRegionAvail().X;
                float label = ui.CalcTextSize("4 W").X + 2 * ui.GetItemSpacing().X;
                int columns = width >= 4 * (label + 90) ? 4 : 2;
                ui.SetNextItemWidth(Math.Clamp(width - label, 90, 224));
                ui.DragInt("1", ref x, .5f, 0, 100);
                ui.PushItemWidth(Math.Clamp(width / columns - label, 90, 224));
                ui.DragInt2("2", ref x, ref y, .5f, 0, 100);
                ui.DragInt3("3", ref x, ref y, ref z, .5f, 0, 100);
                ui.DragInt4("4", ref x, ref y, ref z, ref w, .5f, 0, 100);
                ui.PopItemWidth();
                ui.TextWrapped($"X {x:0.###}    Y {y:0.###}    Z {z:0.###}    W {w:0.###}");
            }, () => (x, y, z, w), () =>
                $"int x = {Integer(x)}, y = {Integer(y)}, z = {Integer(z)}, w = {Integer(w)};"));
        }
        {
            int[] integers = [1, 2];
            float[] singles = [3.5f, 4.5f];
            double[] doubles = [5.75d, 6.75d];
            Add(drag, "DragScalar DragScalarN", Define("Drag scalars", ui =>
            {
                ui.PushItemWidth(Math.Clamp(ui.GetContentRegionAvail().X / 2 - 55, 90, 168));
                ui.DragScalar("int", ref integers[0], .1f, 0, 10);
                ui.DragScalar("float", ref singles[0], .1f, 0, 10);
                ui.DragScalar("double", ref doubles[0], .1f, 0, 10);
                ui.DragScalarN("I", integers, .1f, 0, 10);
                ui.DragScalarN("F", singles, .1f, 0, 10);
                ui.DragScalarN("D", doubles, .1f, 0, 10);
                ui.PopItemWidth();
            }, () => (integers[0], integers[1], singles[0], singles[1], doubles[0], doubles[1]), () =>
                $"int[] integers = {ImmediateSampleSection.Array(integers, Integer)};\n" +
                $"float[] singles = {ImmediateSampleSection.Array(singles, Number)};\n" +
                $"double[] doubles = {ImmediateSampleSection.Array(doubles, Number)};"));
        }
        {
            float low = .2f, high = .8f;
            int start = 24, end = 72;
            Add(drag, "DragFloatRange2 DragIntRange2", Define("Range endpoints", ui =>
            {
                ui.PushItemWidth(Math.Clamp(ui.GetContentRegionAvail().X / 2 - 90, 44, 180));
                ui.DragFloatRange2("F", ref low, ref high, .01f, 0, 1);
                ui.DragIntRange2("I", ref start, ref end, .5f, 0, 100);
                ui.PopItemWidth();
                ui.TextWrapped($"{low:0.00} – {high:0.00}     {start} – {end}");
            }, () => (low, high, start, end), () =>
                $"float low = {Number(low)}, high = {Number(high)};\nint start = {start}, end = {end};"));
        }
    }
}
