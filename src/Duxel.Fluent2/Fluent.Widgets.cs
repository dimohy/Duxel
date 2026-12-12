namespace Duxel.Core;

public static partial class Fluent
{
    /// <summary>Creates a single-line editor with the supplied editing options.</summary>
    public static UiFluentInput Input(string label, UiBinding<string> value, int maxLength, float width, UiInputOptions options)
        => new(label, value, maxLength, width) { Options = options };

    /// <summary>Creates a multiline editor with the supplied editing options.</summary>
    public static UiFluentTextarea Textarea(string label, UiBinding<string> value, int maxLength, float width, float height,
        UiMultilineInputOptions options) => new(label, value, maxLength, width, height) { Options = options };
}

[UiWidgetStyle(typeof(UiToggle<,,,>), typeof(bool), typeof(UiBooleanToggleValue), typeof(UiSpaceButtonBehavior), typeof(UiFluentCheckboxPresentation))]
[UiComponent("Checkbox", UiComponentExposure.Fluent)]
public partial class UiFluentCheckbox;

[UiWidgetStyle(typeof(UiToggle<,,,>), typeof(bool?), typeof(UiNullableToggleValue), typeof(UiSpaceButtonBehavior), typeof(UiFluentCheckboxPresentation))]
[UiComponent("Checkbox", UiComponentExposure.Fluent)]
public partial class UiFluentMixedCheckbox;

[UiWidgetStyle(typeof(UiToggle<,,,>), typeof(bool), typeof(UiBooleanToggleValue), typeof(UiSpaceButtonBehavior), typeof(UiFluentSwitchPresentation))]
[UiComponent("Switch", UiComponentExposure.Fluent)]
public partial class UiFluentSwitch;

[UiWidgetStyle(typeof(UiAccordion<>), typeof(UiFluentAccordionPresentation))]
[UiComponent("Accordion", UiComponentExposure.Fluent)]
public partial class UiFluentAccordion;

[UiWidgetStyle(typeof(UiActivityIndicator<>), typeof(UiFluentActivityIndicatorPresentation))]
[UiComponent("ActivityIndicator", UiComponentExposure.Fluent)]
public partial class UiFluentActivityIndicator;

[UiWidgetStyle(typeof(UiAvatarGroup<>), typeof(UiFluentAvatarGroupPresentation))]
[UiComponent("AvatarGroup", UiComponentExposure.Fluent)]
public partial class UiFluentAvatarGroup;

[UiWidgetStyle(typeof(UiCounterBadge<>), typeof(UiFluentBadgePresentation))]
[UiComponent("CounterBadge", UiComponentExposure.Fluent)]
public partial class UiFluentCounterBadge;

[UiWidgetStyle(typeof(UiBadge<,,>), typeof(Func<UiCounterBadgeValue>), typeof(UiGetterCounterBadgeBehavior), typeof(UiFluentBadgePresentation))]
[UiComponent("CounterBadge", UiComponentExposure.Fluent)]
public partial class UiFluentDynamicCounterBadge;

[UiWidgetStyle(typeof(UiBreadcrumb<>), typeof(UiFluentBreadcrumbPresentation))]
[UiComponent("Breadcrumb", UiComponentExposure.Fluent)]
public partial class UiFluentBreadcrumb;

[UiWidgetStyle(typeof(UiCardFooterWidget))]
[UiComponent("CardFooter", UiComponentExposure.Fluent)]
public partial class UiFluentCardFooter;

[UiWidgetStyle(typeof(UiCardHeaderWidget))]
[UiComponent("CardHeader", UiComponentExposure.Fluent)]
public partial class UiFluentCardHeader;

[UiWidgetStyle(typeof(UiCardNudgeWidget))]
[UiComponent("CardNudge", UiComponentExposure.Fluent)]
public partial class UiFluentCardNudge;

[UiWidgetStyle(typeof(UiCardPreviewWidget))]
[UiComponent("CardPreview", UiComponentExposure.Fluent)]
public partial class UiFluentCardPreview;

[UiWidgetStyle(typeof(UiCard<>), typeof(UiFluentCardPresentation))]
[UiComponent("Card", UiComponentExposure.Fluent)]
public partial class UiFluentCard;

[UiWidgetStyle(typeof(UiCarouselWidget))]
[UiComponent("Carousel", UiComponentExposure.Fluent)]
public partial class UiFluentCarousel;

[UiWidgetStyle(typeof(UiCombobox<>), typeof(UiFluentComboboxPresentation))]
[UiComponent("Combobox", UiComponentExposure.Fluent)]
public partial class UiFluentCombobox;

[UiWidgetStyle(typeof(UiProgress<,>),typeof(UiFluentProgressBehavior),typeof(UiFluentProgressPresentation))]
[UiComponent("ProgressBar",UiComponentExposure.Fluent)]
public partial class UiFluentProgressBar;

[UiWidgetStyle(typeof(UiProgress<,,,>),typeof(Func<UiProgressValue>),typeof(UiGetterProgressSource),typeof(UiFluentProgressBehavior),typeof(UiFluentProgressPresentation))]
[UiComponent("ProgressBar",UiComponentExposure.Fluent)]
public partial class UiFluentDynamicProgressBar;

[UiWidgetStyle(typeof(UiSlider<,>),typeof(UiFluentSliderBehavior),typeof(UiFluentSliderPresentation))]
[UiComponent("Slider",UiComponentExposure.Fluent)]
public partial class UiFluentSlider;

[UiWidgetStyle(typeof(UiDialog<>), typeof(UiFluentDialogPresentation))]
[UiComponent("Dialog", UiComponentExposure.Fluent)]
public partial class UiFluentDialog;

[UiWidgetStyle(typeof(UiDivider<,,>), typeof(Func<string>), typeof(UiGetterTextSource), typeof(UiFluentDividerPresentation))]
[UiComponent("Divider", UiComponentExposure.Fluent)]
public partial class UiFluentDynamicDivider;

[UiWidgetStyle(typeof(UiDrawer<>), typeof(UiFluentDrawerPresentation))]
[UiComponent("Drawer", UiComponentExposure.Fluent)]
public partial class UiFluentDrawer;

[UiWidgetStyle(typeof(UiInlineDrawer<>), typeof(UiFluentDrawerPresentation))]
[UiComponent("InlineDrawer", UiComponentExposure.Fluent)]
public partial class UiFluentInlineDrawer;

[UiWidgetStyle(typeof(UiOverlayDrawer<>), typeof(UiFluentDrawerPresentation))]
[UiComponent("OverlayDrawer", UiComponentExposure.Fluent)]
public partial class UiFluentOverlayDrawer;

[UiWidgetStyle(typeof(UiDropdown<>), typeof(UiFluentDropdownPresentation))]
[UiComponent("Dropdown", UiComponentExposure.Fluent)]
public partial class UiFluentDropdown;

[UiWidgetStyle(typeof(UiCompoundButton<>), typeof(UiReleaseButtonBehavior))]
[UiComponent("CompoundButton", UiComponentExposure.Fluent)]
public partial class UiFluentCompoundButton;

[UiWidgetStyle(typeof(UiMenuBar<>), typeof(UiFluentMenuPresentation))]
[UiComponent("MenuBar", UiComponentExposure.Fluent)]
public partial class UiFluentMenuBar;

[UiWidgetStyle(typeof(UiMenu<>), typeof(UiFluentMenuPresentation))]
[UiComponent("Menu", UiComponentExposure.Fluent)]
public partial class UiFluentMenu;

[UiWidgetStyle(typeof(UiMenu<>), typeof(UiFluentMenuButtonPresentation))]
[UiComponent("MenuButton", UiComponentExposure.Fluent)]
public partial class UiFluentMenuButton;

[UiWidgetStyle(typeof(UiThemeProvider))]
[UiComponent("FluentProvider", UiComponentExposure.Fluent)]
public partial class UiFluentProvider;

[UiWidgetStyle(typeof(UiSplitButton<>), typeof(UiReleaseButtonBehavior))]
[UiComponent("SplitButton", UiComponentExposure.Fluent)]
public partial class UiFluentSplitButton;

[UiWidgetStyle(typeof(UiMultilineInput<,>), typeof(UiFluentMultilineInputBehavior),
    typeof(UiFluentTextareaPresentation<UiFluentMediumTextareaSize, UiFluentOutlineInput>))]
[UiComponent("Textarea", UiComponentExposure.Fluent)]
public partial class UiFluentTextarea;

[UiWidgetStyle(typeof(UiText<,,>),typeof(string),typeof(UiStaticTextSource),typeof(UiFluentTypographyPresentation<UiRegularTypeface,UiFluentType300>))]
[UiComponent("Body1",UiComponentExposure.Fluent)]
public partial class UiFluentBody1;

[UiWidgetStyle(typeof(UiText<,,>),typeof(Func<string>),typeof(UiGetterTextSource),typeof(UiFluentTypographyPresentation<UiRegularTypeface,UiFluentType300>))]
[UiComponent("Body1",UiComponentExposure.Fluent)]
public partial class UiFluentDynamicBody1;

[UiWidgetStyle(typeof(UiText<,,>),typeof(string),typeof(UiStaticTextSource),typeof(UiFluentTypographyPresentation<UiSemiboldTypeface,UiFluentType300>))]
[UiComponent("Body1Strong",UiComponentExposure.Fluent)]
public partial class UiFluentBody1Strong;

[UiWidgetStyle(typeof(UiText<,,>),typeof(Func<string>),typeof(UiGetterTextSource),typeof(UiFluentTypographyPresentation<UiSemiboldTypeface,UiFluentType300>))]
[UiComponent("Body1Strong",UiComponentExposure.Fluent)]
public partial class UiFluentDynamicBody1Strong;

[UiWidgetStyle(typeof(UiText<,,>),typeof(string),typeof(UiStaticTextSource),typeof(UiFluentTypographyPresentation<UiBoldTypeface,UiFluentType300>))]
[UiComponent("Body1Stronger",UiComponentExposure.Fluent)]
public partial class UiFluentBody1Stronger;

[UiWidgetStyle(typeof(UiText<,,>),typeof(Func<string>),typeof(UiGetterTextSource),typeof(UiFluentTypographyPresentation<UiBoldTypeface,UiFluentType300>))]
[UiComponent("Body1Stronger",UiComponentExposure.Fluent)]
public partial class UiFluentDynamicBody1Stronger;

[UiWidgetStyle(typeof(UiText<,,>),typeof(string),typeof(UiStaticTextSource),typeof(UiFluentTypographyPresentation<UiRegularTypeface,UiFluentType400>))]
[UiComponent("Body2",UiComponentExposure.Fluent)]
public partial class UiFluentBody2;

[UiWidgetStyle(typeof(UiText<,,>),typeof(Func<string>),typeof(UiGetterTextSource),typeof(UiFluentTypographyPresentation<UiRegularTypeface,UiFluentType400>))]
[UiComponent("Body2",UiComponentExposure.Fluent)]
public partial class UiFluentDynamicBody2;

[UiWidgetStyle(typeof(UiText<,,>),typeof(string),typeof(UiStaticTextSource),typeof(UiFluentTypographyPresentation<UiRegularTypeface,UiFluentType200>))]
[UiComponent("Caption1",UiComponentExposure.Fluent)]
public partial class UiFluentCaption1;

[UiWidgetStyle(typeof(UiText<,,>),typeof(string),typeof(UiStaticTextSource),typeof(UiFluentTypographyPresentation<UiSemiboldTypeface,UiFluentType200>))]
[UiComponent("Caption1Strong",UiComponentExposure.Fluent)]
public partial class UiFluentCaption1Strong;

[UiWidgetStyle(typeof(UiText<,,>),typeof(Func<string>),typeof(UiGetterTextSource),typeof(UiFluentTypographyPresentation<UiSemiboldTypeface,UiFluentType200>))]
[UiComponent("Caption1Strong",UiComponentExposure.Fluent)]
public partial class UiFluentDynamicCaption1Strong;

[UiWidgetStyle(typeof(UiText<,,>),typeof(string),typeof(UiStaticTextSource),typeof(UiFluentTypographyPresentation<UiBoldTypeface,UiFluentType200>))]
[UiComponent("Caption1Stronger",UiComponentExposure.Fluent)]
public partial class UiFluentCaption1Stronger;

[UiWidgetStyle(typeof(UiText<,,>),typeof(Func<string>),typeof(UiGetterTextSource),typeof(UiFluentTypographyPresentation<UiBoldTypeface,UiFluentType200>))]
[UiComponent("Caption1Stronger",UiComponentExposure.Fluent)]
public partial class UiFluentDynamicCaption1Stronger;

[UiWidgetStyle(typeof(UiText<,,>),typeof(string),typeof(UiStaticTextSource),typeof(UiFluentTypographyPresentation<UiRegularTypeface,UiFluentType100>))]
[UiComponent("Caption2",UiComponentExposure.Fluent)]
public partial class UiFluentCaption2;

[UiWidgetStyle(typeof(UiText<,,>),typeof(Func<string>),typeof(UiGetterTextSource),typeof(UiFluentTypographyPresentation<UiRegularTypeface,UiFluentType100>))]
[UiComponent("Caption2",UiComponentExposure.Fluent)]
public partial class UiFluentDynamicCaption2;

[UiWidgetStyle(typeof(UiText<,,>),typeof(string),typeof(UiStaticTextSource),typeof(UiFluentTypographyPresentation<UiSemiboldTypeface,UiFluentType100>))]
[UiComponent("Caption2Strong",UiComponentExposure.Fluent)]
public partial class UiFluentCaption2Strong;

[UiWidgetStyle(typeof(UiText<,,>),typeof(Func<string>),typeof(UiGetterTextSource),typeof(UiFluentTypographyPresentation<UiSemiboldTypeface,UiFluentType100>))]
[UiComponent("Caption2Strong",UiComponentExposure.Fluent)]
public partial class UiFluentDynamicCaption2Strong;

[UiWidgetStyle(typeof(UiText<,,>),typeof(string),typeof(UiStaticTextSource),typeof(UiFluentTypographyPresentation<UiSemiboldTypeface,UiFluentType500>))]
[UiComponent("Subtitle1",UiComponentExposure.Fluent)]
public partial class UiFluentSubtitle1;

[UiWidgetStyle(typeof(UiText<,,>),typeof(Func<string>),typeof(UiGetterTextSource),typeof(UiFluentTypographyPresentation<UiSemiboldTypeface,UiFluentType500>))]
[UiComponent("Subtitle1",UiComponentExposure.Fluent)]
public partial class UiFluentDynamicSubtitle1;

[UiWidgetStyle(typeof(UiText<,,>),typeof(Func<string>),typeof(UiGetterTextSource),typeof(UiFluentTypographyPresentation<UiSemiboldTypeface,UiFluentType400>))]
[UiComponent("Subtitle2",UiComponentExposure.Fluent)]
public partial class UiFluentDynamicSubtitle2;

[UiWidgetStyle(typeof(UiText<,,>),typeof(string),typeof(UiStaticTextSource),typeof(UiFluentTypographyPresentation<UiBoldTypeface,UiFluentType400>))]
[UiComponent("Subtitle2Stronger",UiComponentExposure.Fluent)]
public partial class UiFluentSubtitle2Stronger;

[UiWidgetStyle(typeof(UiText<,,>),typeof(Func<string>),typeof(UiGetterTextSource),typeof(UiFluentTypographyPresentation<UiBoldTypeface,UiFluentType400>))]
[UiComponent("Subtitle2Stronger",UiComponentExposure.Fluent)]
public partial class UiFluentDynamicSubtitle2Stronger;

[UiWidgetStyle(typeof(UiText<,,>),typeof(string),typeof(UiStaticTextSource),typeof(UiFluentTypographyPresentation<UiSemiboldTypeface,UiFluentType800>))]
[UiComponent("Title1",UiComponentExposure.Fluent)]
public partial class UiFluentTitle1;

[UiWidgetStyle(typeof(UiText<,,>),typeof(Func<string>),typeof(UiGetterTextSource),typeof(UiFluentTypographyPresentation<UiSemiboldTypeface,UiFluentType800>))]
[UiComponent("Title1",UiComponentExposure.Fluent)]
public partial class UiFluentDynamicTitle1;

[UiWidgetStyle(typeof(UiText<,,>),typeof(string),typeof(UiStaticTextSource),typeof(UiFluentTypographyPresentation<UiSemiboldTypeface,UiFluentType700>))]
[UiComponent("Title2",UiComponentExposure.Fluent)]
public partial class UiFluentTitle2;

[UiWidgetStyle(typeof(UiText<,,>),typeof(Func<string>),typeof(UiGetterTextSource),typeof(UiFluentTypographyPresentation<UiSemiboldTypeface,UiFluentType700>))]
[UiComponent("Title2",UiComponentExposure.Fluent)]
public partial class UiFluentDynamicTitle2;

[UiWidgetStyle(typeof(UiText<,,>),typeof(string),typeof(UiStaticTextSource),typeof(UiFluentTypographyPresentation<UiSemiboldTypeface,UiFluentType600>))]
[UiComponent("Title3",UiComponentExposure.Fluent)]
public partial class UiFluentTitle3;

[UiWidgetStyle(typeof(UiText<,,>),typeof(Func<string>),typeof(UiGetterTextSource),typeof(UiFluentTypographyPresentation<UiSemiboldTypeface,UiFluentType600>))]
[UiComponent("Title3",UiComponentExposure.Fluent)]
public partial class UiFluentDynamicTitle3;

[UiWidgetStyle(typeof(UiText<,,>),typeof(string),typeof(UiStaticTextSource),typeof(UiFluentTypographyPresentation<UiSemiboldTypeface,UiFluentType900>))]
[UiComponent("LargeTitle",UiComponentExposure.Fluent)]
public partial class UiFluentLargeTitle;

[UiWidgetStyle(typeof(UiText<,,>),typeof(Func<string>),typeof(UiGetterTextSource),typeof(UiFluentTypographyPresentation<UiSemiboldTypeface,UiFluentType900>))]
[UiComponent("LargeTitle",UiComponentExposure.Fluent)]
public partial class UiFluentDynamicLargeTitle;

[UiWidgetStyle(typeof(UiText<,,>),typeof(string),typeof(UiStaticTextSource),typeof(UiFluentTypographyPresentation<UiSemiboldTypeface,UiFluentType1000>))]
[UiComponent("Display",UiComponentExposure.Fluent)]
public partial class UiFluentDisplay;

[UiWidgetStyle(typeof(UiText<,,>),typeof(Func<string>),typeof(UiGetterTextSource),typeof(UiFluentTypographyPresentation<UiSemiboldTypeface,UiFluentType1000>))]
[UiComponent("Display",UiComponentExposure.Fluent)]
public partial class UiFluentDynamicDisplay;

[UiWidgetStyle(typeof(UiHeadsUpDisplayWidget))]
[UiComponent("HeadsUpDisplay", UiComponentExposure.Fluent)]
public partial class UiFluentHeadsUpDisplay;

[UiWidgetStyle(typeof(UiIcon))]
[UiComponent("Icon", UiComponentExposure.Fluent)]
public partial class UiFluentStandaloneIcon;

[UiWidgetStyle(typeof(UiImage))]
[UiComponent("Image", UiComponentExposure.Fluent)]
public partial class UiFluentImage;

[UiWidgetStyle(typeof(UiInfoLabel))]
[UiComponent("InfoLabel", UiComponentExposure.Fluent)]
public partial class UiFluentInfoLabel;

[UiWidgetStyle(typeof(UiInteractionTag<>), typeof(UiFluentTagPresentation))]
[UiComponent("InteractionTag", UiComponentExposure.Fluent)]
public partial class UiFluentInteractionTag;

[UiWidgetStyle(typeof(UiLabel))]
[UiComponent("Label", UiComponentExposure.Fluent)]
public partial class UiFluentLabel;

[UiWidgetStyle(typeof(UiList<>), typeof(UiFluentListPresentation))]
[UiComponent("List", UiComponentExposure.Fluent)]
public partial class UiFluentList;

[UiWidgetStyle(typeof(UiMessageBarActionsWidget))]
[UiComponent("MessageBarActions", UiComponentExposure.Fluent)]
public partial class UiFluentMessageBarActions;

[UiWidgetStyle(typeof(UiMessageBarBodyWidget))]
[UiComponent("MessageBarBody", UiComponentExposure.Fluent)]
public partial class UiFluentMessageBarBody;

[UiWidgetStyle(typeof(UiMessageBarTitleWidget))]
[UiComponent("MessageBarTitle", UiComponentExposure.Fluent)]
public partial class UiFluentMessageBarTitle;

[UiWidgetStyle(typeof(UiMessageBar<>), typeof(UiFluentMessageBarPresentation))]
[UiComponent("MessageBar", UiComponentExposure.Fluent)]
public partial class UiFluentMessageBar;

[UiWidgetStyle(typeof(UiNavigationBarWidget))]
[UiComponent("NavigationBar", UiComponentExposure.Fluent)]
public partial class UiFluentNavigationBar;

[UiWidgetStyle(typeof(UiNav<,>), typeof(UiFluentNavBehavior), typeof(UiFluentNavPresentation))]
[UiComponent("Nav", UiComponentExposure.Fluent)]
public partial class UiFluentNav;

[UiWidgetStyle(typeof(UiPersona<,>), typeof(UiFluentPersonaPresentation), typeof(UiFluentAvatarPresentation))]
[UiComponent("Persona", UiComponentExposure.Fluent)]
public partial class UiFluentPersona;

[UiWidgetStyle(typeof(UiPopover<>), typeof(UiFluentPopoverPresentation))]
[UiComponent("Popover", UiComponentExposure.Fluent)]
public partial class UiFluentPopover;

[UiWidgetStyle(typeof(UiPresenceBadge<>), typeof(UiFluentPresenceBadgePresentation))]
[UiComponent("PresenceBadge", UiComponentExposure.Fluent)]
public partial class UiFluentPresenceBadge;

[UiWidgetStyle(typeof(UiProgressIndicatorWidget<,>), typeof(UiFluentProgressBehavior), typeof(UiFluentProgressPresentation))]
[UiComponent("ProgressIndicator", UiComponentExposure.Fluent)]
public partial class UiFluentProgressIndicator;

[UiWidgetStyle(typeof(UiRatingDisplay<>), typeof(UiFluentRatingDisplayPresentation))]
[UiComponent("RatingDisplay", UiComponentExposure.Fluent)]
public partial class UiFluentRatingDisplay;

[UiWidgetStyle(typeof(UiRating<,>), typeof(UiFluentRatingBehavior), typeof(UiFluentRatingPresentation))]
[UiComponent("Rating", UiComponentExposure.Fluent)]
public partial class UiFluentRating;

[UiWidgetStyle(typeof(UiSearchBox<>), typeof(UiFluentSearchBoxPresentation))]
[UiComponent("SearchBox", UiComponentExposure.Fluent)]
public partial class UiFluentSearchBox;

[UiWidgetStyle(typeof(UiSegmentedControlWidget<,>), typeof(UiSegmentedControlReleaseBehavior), typeof(UiFluentSegmentedControlPresentation))]
[UiComponent("SegmentedControl", UiComponentExposure.Fluent)]
public partial class UiFluentSegmentedControl;

[UiWidgetStyle(typeof(UiSelect<>), typeof(UiFluentSelectPresentation))]
[UiComponent("Select", UiComponentExposure.Fluent)]
public partial class UiFluentSelect;

[UiWidgetStyle(typeof(UiShimmerWidget))]
[UiComponent("Shimmer", UiComponentExposure.Fluent)]
public partial class UiFluentShimmer;

[UiWidgetStyle(typeof(UiSkeletonWidget))]
[UiComponent("Skeleton", UiComponentExposure.Fluent)]
public partial class UiFluentSkeleton;

[UiWidgetStyle(typeof(UiSkeletonItem<>), typeof(UiFluentSkeletonPresentation))]
[UiComponent("SkeletonItem", UiComponentExposure.Fluent)]
public partial class UiFluentSkeletonItem;

[UiWidgetStyle(typeof(UiSpinButton<>), typeof(UiFluentSpinButtonPresentation))]
[UiComponent("SpinButton", UiComponentExposure.Fluent)]
public partial class UiFluentSpinButton;

[UiWidgetStyle(typeof(UiTag<>), typeof(UiFluentTagPresentation))]
[UiComponent("Tag", UiComponentExposure.Fluent)]
public partial class UiFluentTag;

[UiWidgetStyle(typeof(UiToolbar<>), typeof(UiFluentToolbarPresentation))]
[UiComponent("Toolbar", UiComponentExposure.Fluent)]
public partial class UiFluentToolbar;

[UiWidgetStyle(typeof(UiTree<>), typeof(UiFluentTreePresentation))]
[UiComponent("Tree", UiComponentExposure.Fluent)]
public partial class UiFluentTree;
