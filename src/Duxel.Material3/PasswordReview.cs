using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Labels for the optional review sheet shown after a secure field generates a password.</summary>
[UiDslOptions]
public sealed record Material3PasswordReviewOptions(string Title = "Review generated password",
    string PasswordLabel = "Generated password", string AcceptLabel = "Use password", string CancelLabel = "Cancel",
    string CloseLabel = "Close");

public static partial class Material
{
    private static UiWidget WithPasswordReview(UiWidget field, UiPasswordGenerationReview review,
        Material3PasswordReviewOptions options, bool reducedMotion)
    {
        var position = new UiBinding<Material3SheetValue>(
            () => review.Candidate is null ? Material3SheetValue.Hidden : Material3SheetValue.Expanded,
            value => { if (value == Material3SheetValue.Hidden) review.Cancel(); });
        var candidate = new UiBinding<string>(() => review.Candidate ?? string.Empty, static _ => { });
        var sheet = ModalBottomSheet(options.Title, position,
            Dux.Column(new UiFlexOptions(Spacing: 12, CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
                OutlinedSecureTextField(options.PasswordLabel, candidate, readOnly: true),
                Dux.Wrap(new UiWrapOptions(Spacing: 8, RunSpacing: 8),
                    TextButton(options.CancelLabel, review.Cancel), Button(options.AcceptLabel, review.Accept))),
            new(SkipPartiallyExpanded: true, MaxWidth: 440, ShowDragHandle: false, ReducedMotion: reducedMotion),
            closeLabel: options.CloseLabel);
        return Dux.Column(new UiFlexOptions(MainAxisSize: UiMainAxisSize.Min), field, sheet);
    }
}
