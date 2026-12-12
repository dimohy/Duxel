using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Duxel.Platform.Windows;

[StructLayout(LayoutKind.Sequential)]
internal readonly record struct UiaPoint(double X, double Y);

// ITextProvider, ITextProvider2 and ITextRangeProvider in the Windows SDK UIAutomationCore.h.
[GeneratedComInterface, Guid("3589c92c-63f3-4367-99bb-ada653b77cf2")]
internal partial interface IUiaText
{
    [PreserveSig] int GetSelection(out nint ranges);
    [PreserveSig] int GetVisibleRanges(out nint ranges);
    [PreserveSig] int RangeFromChild(nint child, out nint range);
    [PreserveSig] int RangeFromPoint(UiaPoint point, out nint range);
    [PreserveSig] int GetDocumentRange(out nint range);
    [PreserveSig] int GetSupportedTextSelection(out int mode);
}

[GeneratedComInterface, Guid("0dc5e6ed-3e16-4bf1-8f9a-a979878bc195")]
internal partial interface IUiaText2 : IUiaText
{
    [PreserveSig] int RangeFromAnnotation(nint annotation, out nint range);
    [PreserveSig] int GetCaretRange(out int isActive, out nint range);
}

[GeneratedComInterface, Guid("5347ad7b-c355-46f8-aff5-909033582f63")]
internal partial interface IUiaTextRange
{
    [PreserveSig] int Clone(out nint range);
    [PreserveSig] int Compare(nint target, out int same);
    [PreserveSig] int CompareEndpoints(int endpoint, nint target, int targetEndpoint, out int comparison);
    [PreserveSig] int ExpandToEnclosingUnit(int unit);
    [PreserveSig] int FindAttribute(int attribute, UiaVariant value, int backward, out nint range);
    [PreserveSig] int FindText(nint text, int backward, int ignoreCase, out nint range);
    [PreserveSig] int GetAttributeValue(int attribute, out UiaVariant value);
    [PreserveSig] int GetBoundingRectangles(out nint rectangles);
    [PreserveSig] int GetEnclosingElement(out nint element);
    [PreserveSig] int GetText(int maxLength, out nint text);
    [PreserveSig] int Move(int unit, int count, out int moved);
    [PreserveSig] int MoveEndpointByUnit(int endpoint, int unit, int count, out int moved);
    [PreserveSig] int MoveEndpointByRange(int endpoint, nint target, int targetEndpoint);
    [PreserveSig] int Select();
    [PreserveSig] int AddToSelection();
    [PreserveSig] int RemoveFromSelection();
    [PreserveSig] int ScrollIntoView(int alignToTop);
    [PreserveSig] int GetChildren(out nint children);
}

internal static partial class UiaNative
{
    internal const int TextPattern = 10014;
    internal const int TextPattern2 = 10024;
    internal const int TextPatternAvailable = 30040;
    internal const int TextPattern2Available = 30119;
    internal const int TextSelectionChangedEvent = 20014;
    internal const int TextChangedEvent = 20015;
    internal const int ForegroundColorAttribute = 40008;
    internal const int IsReadOnlyAttribute = 40015;

    [LibraryImport("oleaut32.dll")]
    private static partial nint SafeArrayCreateVectorEx(ushort type, int lowerBound, uint count, in Guid itemInterface);

    [LibraryImport("UIAutomationCore.dll")]
    internal static partial int UiaGetReservedNotSupportedValue(out nint value);

    internal static unsafe nint TextRanges(ReadOnlySpan<UiaTextRangeProvider> ranges)
    {
        var itemInterface = typeof(IUiaTextRange).GUID;
        var array = SafeArrayCreateVectorEx(13, 0, (uint)ranges.Length, in itemInterface);
        if (array == 0)
            throw new OutOfMemoryException();
        if (ranges.IsEmpty)
            return array;
        try
        {
            Marshal.ThrowExceptionForHR(SafeArrayAccessData(array, out var data));
            try
            {
                var pointers = (nint*)data;
                for (var index = 0; index < ranges.Length; index++)
                    pointers[index] = Pointer<IUiaTextRange>(ranges[index]);
            }
            finally { Marshal.ThrowExceptionForHR(SafeArrayUnaccessData(array)); }
            return array;
        }
        catch { SafeArrayDestroy(array); throw; }
    }

    internal static unsafe nint TextRectangles(ReadOnlySpan<UiaBounds> rectangles)
    {
        var array = SafeArrayCreateVector(5, 0, checked((uint)rectangles.Length * 4));
        if (array == 0)
            throw new OutOfMemoryException();
        if (rectangles.IsEmpty)
            return array;
        try
        {
            Marshal.ThrowExceptionForHR(SafeArrayAccessData(array, out var data));
            try { rectangles.CopyTo(new Span<UiaBounds>((void*)data, rectangles.Length)); }
            finally { Marshal.ThrowExceptionForHR(SafeArrayUnaccessData(array)); }
            return array;
        }
        catch { SafeArrayDestroy(array); throw; }
    }
}
