using System.Linq;
using System.Numerics;
using Content.Client.Resources;
using Content.Client._WH40K.Dialogue;
using Content.Client._WH40K.UserInterface;
using Content.Shared._WH40K.Dialogue;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.IoC;
using Robust.Shared.Maths;
using Robust.Shared.Input;
using Robust.Shared.Timing;
using Robust.Shared.Utility;
using static Robust.Client.UserInterface.Controls.BoxContainer;

namespace Content.Client._WH40K.Dialogue.UI;

public sealed class DialogueOverlay : LayoutContainer
{
    private const string BodyLabelStyleId = "dialogueBodyLabel";
    private const string SpeakerFontPath = "/Fonts/NotoSansDisplay/NotoSansDisplay-Bold.ttf";
    private const string BodyFontPath = "/Fonts/NotoSansDisplay/NotoSansDisplay-Regular.ttf";
    private const string BodyItalicFontPath = "/Fonts/NotoSansDisplay/NotoSansDisplay-Italic.ttf";
    private const string BodyBoldFontPath = "/Fonts/NotoSansDisplay/NotoSansDisplay-Bold.ttf";
    private const string BodyBoldItalicFontPath = "/Fonts/NotoSansDisplay/NotoSansDisplay-BoldItalic.ttf";
    private const string ContinueFontPath = "/Fonts/NotoSansDisplay/NotoSansDisplay-Bold.ttf";
    private const float DialogueContentMargin = 30f;
    private const int DialogueContentSeparation = 14;
    private const float SpeakerPlateHeight = 38f;
    private const float ContinueRowMinHeight = 36f;
    // This keeps the continue glyph optically above the bottom border without
    // making the footer's measured height disagree with its arranged height.
    private const float ContinueBottomInset = 7f;
    private const float ContinueRowHeight = ContinueRowMinHeight + ContinueBottomInset;
    private const float ChoiceButtonMinHeight = 46f;
    private const int ChoiceButtonGap = 8;
    private const float ConversationColumnGap = 22f;
    private const float StackedRowGap = 12f;
    private const float ConversationBodyShare = 1.15f / 2.15f;
    private const float StackedBodyShare = 0.36f;
    private const float ChoicePanelSideLeftPadding = 18f;
    private const float ChoicePanelStackedTopPadding = 10f;
    private const float ChoiceScrollbarAndListInset = 16f;
    private const float ChoiceSectionHeaderHeight = 30f;
    private const float ChoiceColumnsMinWidth = 1020f;
    private const float ChoiceRevealDuration = 0.18f;
    private const float PanelEntranceDuration = 0.24f;
    private const float PanelResizeDuration = 0.26f;
    private const float ActorEntranceDuration = 0.34f;
    private const float ActorEntranceDistance = 120f;
    private static readonly Color DialogueTextColor = DialogueMarkupTags.SpeechColor;
    private static readonly Color ThoughtTextColor = DialogueMarkupTags.ThoughtColor;
    private static readonly Color NarrationTextColor = DialogueMarkupTags.ActionColor;
    private static readonly Color AccentGold = new(215, 190, 132);
    private static readonly Color AccentGoldBright = new(246, 221, 159);
    private static readonly Color PanelBackground = Wh40kInterfaceTheme.TableRow.WithAlpha(0.95f);
    private static readonly Color PanelInnerBackground = Wh40kInterfaceTheme.TableAlternateRow.WithAlpha(0.93f);
    private static readonly Color ChoiceTextColor = new(255, 247, 225);
    private static readonly Color ChoiceDisabledTextColor = new(218, 204, 176);
    private const string CloseIconPath = "/Textures/_WH40K/Interface/dialogue-close.svg.192dpi.png";
    private const float CloseIconSize = 24f;
    private static readonly Color CancelIconNormalColor = new(186, 62, 52);
    private static readonly Color CancelIconHoverColor = new(235, 92, 76);
    private static readonly Color CancelIconPressedColor = new(146, 46, 38);
    private static readonly Color CancelIconDisabledColor = new Color(186, 62, 52).WithAlpha(0.35f);
    private static readonly DialogueCutCornerStyleBox DialoguePanelStyle = new()
    {
        BackgroundColor = PanelBackground,
        BorderColor = AccentGold,
        BorderThickness = new Thickness(1.5f),
        CornerCut = 18f
    };
    // Interactive controls deliberately use the engine's regular StyleBoxFlat path. The custom
    // primitive-based cut-corner box is suitable for dark decoration, but its vertex colour path
    // makes authored button palettes much darker than ordinary UI colours.
    private static readonly StyleBoxFlat ChoiceButtonNormalStyle = CreateChoiceButtonStyle(
        Wh40kInterfaceTheme.TableRow.WithAlpha(0.6f),
        Wh40kInterfaceTheme.Border.WithAlpha(0.67f));
    private static readonly StyleBoxFlat ChoiceButtonHoverStyle = CreateChoiceButtonStyle(
        new Color(54, 45, 25, 220),
        AccentGoldBright);
    private static readonly StyleBoxFlat ChoiceButtonPressedStyle = CreateChoiceButtonStyle(
        new Color(37, 30, 18, 240),
        AccentGold);
    private static readonly StyleBoxFlat ChoiceButtonDisabledStyle = CreateChoiceButtonStyle(
        Wh40kInterfaceTheme.TableRow.WithAlpha(0.86f),
        Wh40kInterfaceTheme.Border);
    private static readonly StyleBoxFlat ContinueIndicatorStyle = new()
    {
        BackgroundColor = Color.Transparent,
        BorderColor = Color.Transparent,
        BorderThickness = new Thickness(0f),
        ContentMarginLeftOverride = 0f,
        ContentMarginRightOverride = 0f,
        ContentMarginTopOverride = 0f,
        ContentMarginBottomOverride = 0f
    };
    private static readonly StyleBoxFlat CancelButtonStyle = new()
    {
        BackgroundColor = Color.Transparent,
        BorderColor = Color.Transparent,
        BorderThickness = new Thickness(0f),
        ContentMarginLeftOverride = 0f,
        ContentMarginRightOverride = 0f,
        ContentMarginTopOverride = 0f,
        ContentMarginBottomOverride = 0f
    };
    private static readonly StyleBoxFlat CancelButtonHoverStyle = new()
    {
        BackgroundColor = new Color(62, 24, 22, 165),
        BorderColor = CancelIconHoverColor.WithAlpha(0.75f),
        BorderThickness = new Thickness(1f),
        ContentMarginLeftOverride = 0f,
        ContentMarginRightOverride = 0f,
        ContentMarginTopOverride = 0f,
        ContentMarginBottomOverride = 0f
    };
    private static readonly StyleBoxFlat CancelButtonPressedStyle = new()
    {
        BackgroundColor = new Color(46, 18, 16, 220),
        BorderColor = CancelIconNormalColor,
        BorderThickness = new Thickness(1f),
        ContentMarginLeftOverride = 0f,
        ContentMarginRightOverride = 0f,
        ContentMarginTopOverride = 0f,
        ContentMarginBottomOverride = 0f
    };
    private static readonly StyleBoxFlat ChoicePanelSideStyle = new()
    {
        BackgroundColor = Color.Transparent,
        BorderColor = new Color(118, 102, 70, 140),
        BorderThickness = new Thickness(1f, 0f, 0f, 0f),
        ContentMarginLeftOverride = ChoicePanelSideLeftPadding,
        ContentMarginTopOverride = 0f
    };
    private static readonly StyleBoxFlat ChoicePanelStackedStyle = new()
    {
        BackgroundColor = Color.Transparent,
        BorderColor = new Color(118, 102, 70, 140),
        BorderThickness = new Thickness(0f, 1f, 0f, 0f),
        ContentMarginLeftOverride = 0f,
        ContentMarginTopOverride = ChoicePanelStackedTopPadding
    };

    private readonly IResourceCache _resourceCache;
    private readonly StyleBoxFlat _dimStyle;
    private readonly PanelContainer _dimPanel;
    private readonly DialogueVignetteControl _vignette;
    private readonly LayoutContainer _actorStage;
    private readonly LayoutContainer _leftActorPanel;
    private readonly LayoutContainer _rightActorPanel;
    private readonly DialoguePortraitView _leftActorView;
    private readonly DialoguePortraitView _rightActorView;
    private readonly PanelContainer _dialoguePanel;
    private readonly BoxContainer _dialogueContent;
    private readonly LayoutContainer _conversationColumns;
    private readonly PanelContainer _choicePanel;
    private readonly Label _choiceHint;
    private readonly BoxContainer _header;
    private readonly Control _headerSpacer;
    private readonly PanelContainer _speakerPlate;
    private readonly Label _speakerLabel;
    private readonly DialogueTypewriterLabel _bodyLabel;
    private readonly ScrollContainer _bodyScroll;
    private readonly ScrollContainer _choiceArea;
    private readonly BoxContainer _choiceList;
    private readonly BoxContainer _footer;
    private readonly ContainerButton _cancelButton;
    private readonly TextureRect _cancelIcon;
    private bool _cancelHovered;
    private readonly Button _continueButton;
    private readonly List<DialogueChoiceButton> _choiceButtons = new();
    private DialogueSceneData? _scene;
    private Vector2? _layoutViewport;
    private bool _layoutHasChoices;
    private float _effectiveWindowMargin = 48f;
    private float _baseActorWidth = 540f;
    private float _baseActorHeight = 1000f;
    private float _baseActorOverlap = 475f;
    private float _baseActorScale = 20f;
    private float _baseLeftActorOffsetX = -350f;
    private float _baseLeftActorOffsetY = 200f;
    private float _baseRightActorOffsetX = 350f;
    private float _baseRightActorOffsetY = 200f;
    private float _baseActorWindowOverlap = 40f;
    private float _baseActorStageOffsetY;
    private float _actorFitScale = 1f;
    private DialogueActorSide _initiatorSide = DialogueActorSide.Left;
    private DialogueActorSide _npcSide = DialogueActorSide.Right;
    private bool _showActors = true;
    private bool _dimInactiveActors = true;
    private float _inactiveActorOpacity = 0.76f;
    private bool _sceneWindowVisible = true;
    private bool _sceneActorsVisible = true;
    private bool _sceneDimVisible = true;
    private Font _speakerFont = default!;
    private Font _continueFont = default!;
    private int _bodyBaseFontSize = 18;
    private Font? _choiceFont;
    private Font? _choiceItalicFont;
    private Font? _choiceBoldFont;
    private Font? _choiceBoldItalicFont;
    private DialogueLineType _currentLineType = DialogueLineType.Speech;
    private Color _currentBodyTextColor = DialogueTextColor;
    private float _panelEntranceElapsed = PanelEntranceDuration;
    private float _panelResizeElapsed = PanelResizeDuration;
    private float _panelResizeStartHeight;
    private float _panelResizeTargetHeight;
    private float _continueShimmerTime;
    private float _choiceRevealElapsed = ChoiceRevealDuration;
    private bool _choicesVisible;
    private bool _choicesDisabled;
    private float _leftActorTargetOffsetX;
    private float _leftActorTargetOffsetY;
    private float _rightActorTargetOffsetX;
    private float _rightActorTargetOffsetY;
    private float _leftActorEntranceDelay;
    private float _rightActorEntranceDelay;
    private float _leftActorEntranceElapsed = ActorEntranceDuration;
    private float _rightActorEntranceElapsed = ActorEntranceDuration;

    public event Action? AdvancePressed;
    public event Action? TextAreaPressed;
    public event Action<int>? ChoiceSelected;
    public event Action? CancelPressed;

    public DialogueOverlay()
    {
        _resourceCache = IoCManager.Resolve<IResourceCache>();
        InheritChildMeasure = false;
        MouseFilter = MouseFilterMode.Stop;
        Visible = false;

        _dimStyle = new StyleBoxFlat
        {
            BackgroundColor = Color.Black.WithAlpha(0.38f)
        };

        _dimPanel = new PanelContainer
        {
            PanelOverride = _dimStyle,
            HorizontalExpand = true,
            VerticalExpand = true
        };

        AddChild(_dimPanel);
        SetAnchorPreset(_dimPanel, LayoutPreset.Wide);

        _vignette = new DialogueVignetteControl();
        AddChild(_vignette);
        SetAnchorPreset(_vignette, LayoutPreset.Wide);
        _vignette.SetPositionInParent(1);

        _actorStage = new LayoutContainer
        {
            Name = "DialogueActorStage",
            HorizontalExpand = true,
            MinSize = new Vector2(0f, 400f)
        };

        _leftActorView = CreateActorView(Direction.East);
        _rightActorView = CreateActorView(Direction.West);
        _leftActorPanel = CreateActorPanel(_leftActorView);
        _rightActorPanel = CreateActorPanel(_rightActorView);
        _actorStage.AddChild(_leftActorPanel);
        _actorStage.AddChild(_rightActorPanel);

        AddChild(_actorStage);
        SetAnchorPreset(_actorStage, LayoutPreset.BottomWide);
        SetGrowHorizontal(_actorStage, GrowDirection.Constrain);
        _actorStage.SetPositionInParent(2);

        _dialoguePanel = new PanelContainer
        {
            Name = "DialoguePanel",
            HorizontalExpand = false,
            // Make the panel itself the click target whenever the pointer is not
            // over a real button.  PanelContainer defaults to Ignore, which was
            // why clicks in the text area previously reached only the overlay.
            MouseFilter = MouseFilterMode.Stop,
            MinSize = new Vector2(540f, 180f),
            MaxSize = new Vector2(980f, 230f),
            PanelOverride = DialoguePanelStyle
        };

        AddChild(_dialoguePanel);
        SetAnchorPreset(_dialoguePanel, LayoutPreset.CenterBottom);
        _dialoguePanel.SetPositionInParent(3);

        _dialogueContent = new BoxContainer
        {
            Orientation = LayoutOrientation.Vertical,
            HorizontalExpand = true,
            VerticalExpand = true,
            Margin = new Thickness(DialogueContentMargin),
            SeparationOverride = DialogueContentSeparation
        };

        _dialoguePanel.AddChild(_dialogueContent);
        _dialoguePanel.OnKeyBindDown += HandleDialoguePanelKeyBindDown;
        _dialogueContent.OnKeyBindDown += HandleDialoguePanelKeyBindDown;

        _speakerPlate = new PanelContainer
        {
            HorizontalExpand = true,
            Visible = false,
            MinSize = new Vector2(0f, SpeakerPlateHeight),
            PanelOverride = new DialogueCutCornerStyleBox
            {
                BackgroundColor = PanelInnerBackground,
                BorderColor = new Color(118, 102, 70),
                BorderThickness = new Thickness(1f),
                CornerCut = 10f
            }
        };

        _speakerLabel = new Label
        {
            FontColorOverride = AccentGoldBright,
            ClipText = true,
            HorizontalExpand = true,
            VAlign = Label.VAlignMode.Center,
            Margin = new Thickness(14f, 4f, 14f, 4f)
        };

        _speakerPlate.AddChild(_speakerLabel);
        _speakerPlate.OnKeyBindDown += HandleDialoguePanelKeyBindDown;

        _cancelButton = new ContainerButton
        {
            Visible = false,
            MinSize = new Vector2(SpeakerPlateHeight, SpeakerPlateHeight),
            MaxSize = new Vector2(SpeakerPlateHeight, SpeakerPlateHeight),
            StyleBoxOverride = CancelButtonStyle
        };

        _cancelIcon = new TextureRect
        {
            Texture = _resourceCache.GetResource<TextureResource>(CloseIconPath).Texture,
            SetSize = new Vector2(CloseIconSize, CloseIconSize),
            Stretch = TextureRect.StretchMode.KeepAspectCentered,
            HorizontalAlignment = HAlignment.Center,
            VerticalAlignment = VAlignment.Center,
            MouseFilter = MouseFilterMode.Ignore,
            ModulateSelfOverride = CancelIconNormalColor
        };

        _cancelButton.AddChild(_cancelIcon);
        _cancelButton.OnMouseEntered += _ =>
        {
            _cancelHovered = true;
            ApplyCancelButtonStyle(hovered: true);
        };
        _cancelButton.OnMouseExited += _ =>
        {
            _cancelHovered = false;
            ApplyCancelButtonStyle(hovered: false);
        };
        _cancelButton.OnButtonDown += _ => ApplyCancelButtonStyle(hovered: true, pressed: true);
        _cancelButton.OnButtonUp += _ => ApplyCancelButtonStyle(_cancelHovered);
        _cancelButton.OnPressed += _ => CancelPressed?.Invoke();

        _header = new BoxContainer
        {
            Orientation = LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            MinSize = new Vector2(0f, SpeakerPlateHeight),
            SeparationOverride = 8,
            Visible = false
        };

        _header.OnKeyBindDown += HandleDialoguePanelKeyBindDown;
        _header.AddChild(_speakerPlate);
        _headerSpacer = new Control
        {
            HorizontalExpand = true
        };
        _header.AddChild(_headerSpacer);
        _header.AddChild(_cancelButton);
        _dialogueContent.AddChild(_header);

        _bodyLabel = new DialogueTypewriterLabel
        {
            StyleIdentifier = BodyLabelStyleId,
            HorizontalExpand = true,
            VerticalAlignment = VAlignment.Top,
            LineHeightScale = 1.08f
        };

        _bodyLabel.OnKeyBindDown += HandleDialoguePanelKeyBindDown;
        _bodyScroll = new ScrollContainer
        {
            Name = "DialogueBodyScroll",
            HorizontalExpand = true,
            VerticalExpand = true,
            HScrollEnabled = false,
            ReserveScrollbarSpace = true
        };
        _bodyScroll.AddChild(_bodyLabel);
        _conversationColumns = new LayoutContainer
        {
            HorizontalExpand = true,
            VerticalExpand = true,
            InheritChildMeasure = false
        };
        _conversationColumns.AddChild(_bodyScroll);
        _dialogueContent.AddChild(_conversationColumns);

        _choiceArea = new ScrollContainer
        {
            Name = "DialogueChoicesScroll",
            HorizontalExpand = true,
            VerticalExpand = true,
            HScrollEnabled = false,
            ReserveScrollbarSpace = true,
            Visible = false
        };

        _choiceList = new BoxContainer
        {
            Name = "DialogueChoicesList",
            Orientation = LayoutOrientation.Vertical,
            HorizontalExpand = true,
            SeparationOverride = ChoiceButtonGap,
            Margin = new Thickness(0f, 2f, 6f, 2f)
        };
        _choiceArea.AddChild(_choiceList);
        _choiceArea.OnKeyBindDown += HandleDialoguePanelKeyBindDown;
        var choiceContent = new BoxContainer
        {
            Orientation = LayoutOrientation.Vertical,
            SeparationOverride = 8
        };
        choiceContent.AddChild(new Label
        {
            Text = Loc.GetString("heretek-dialogue-ui-your-response"),
            FontColorOverride = AccentGold,
            Margin = new Thickness(4f, 0f, 0f, 0f)
        });
        choiceContent.AddChild(_choiceArea);
        _choiceHint = new Label
        {
            Name = "DialogueChoicesHint",
            SetHeight = 20f,
            ClipText = true,
            HorizontalExpand = true,
            FontColorOverride = AccentGold,
            Align = Label.AlignMode.Right,
            MouseFilter = MouseFilterMode.Ignore,
            Visible = false
        };
        choiceContent.AddChild(_choiceHint);
        _choicePanel = new PanelContainer
        {
            Name = "DialogueChoicesPanel",
            HorizontalExpand = true,
            VerticalExpand = true,
            Visible = false,
            PanelOverride = ChoicePanelSideStyle
        };
        _choicePanel.AddChild(choiceContent);
        _conversationColumns.AddChild(_choicePanel);
        // Constrain both measurement and arrangement to the same anchored slots.
        // BoxContainer measures expanding children sequentially at wider sizes,
        // which can replace a rich label's wrapping between arrange passes.
        SetGrowHorizontal(_bodyScroll, GrowDirection.Constrain);
        SetGrowVertical(_bodyScroll, GrowDirection.Constrain);
        SetGrowHorizontal(_choicePanel, GrowDirection.Constrain);
        SetGrowVertical(_choicePanel, GrowDirection.Constrain);

        _footer = new BoxContainer
        {
            Orientation = LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            Visible = false,
            MinSize = new Vector2(0f, ContinueRowHeight)
        };

        _footer.OnKeyBindDown += HandleDialoguePanelKeyBindDown;

        _footer.AddChild(new Control
        {
            HorizontalExpand = true
        });

        _continueButton = new Button
        {
            Text = Loc.GetString("heretek-dialogue-ui-continue"),
            Visible = false,
            ReservesSpace = true,
            MinSize = new Vector2(64f, ContinueRowMinHeight),
            MaxSize = new Vector2(64f, ContinueRowMinHeight),
            // The footer owns the bottom inset. Keeping this margin horizontal
            // prevents the button from changing the measured footer height.
            Margin = new Thickness(0f, 0f, 6f, 0f),
            StyleBoxOverride = ContinueIndicatorStyle
        };

        _continueButton.Label.FontColorOverride = AccentGoldBright;
        _continueButton.OnMouseEntered += _ => ApplyContinueButtonStyle(hovered: true);
        _continueButton.OnMouseExited += _ => ApplyContinueButtonStyle(hovered: false);
        _continueButton.OnPressed += _ => AdvancePressed?.Invoke();
        _footer.AddChild(_continueButton);
        _dialogueContent.AddChild(_footer);
    }

    private static DialoguePortraitView CreateActorView(Direction direction)
    {
        return new DialoguePortraitView
        {
            HorizontalExpand = true,
            VerticalExpand = true,
            Stretch = SpriteView.StretchMode.Fit,
            OverrideDirection = direction,
            Scale = new Vector2(10f, 10f)
        };
    }

    private static LayoutContainer CreateActorPanel(SpriteView actorView)
    {
        var actorPanel = new LayoutContainer
        {
            SetSize = new Vector2(280f, 320f),
            VerticalAlignment = VAlignment.Bottom,
            Visible = false
        };

        actorPanel.AddChild(actorView);
        SetAnchorPreset(actorPanel, LayoutPreset.CenterBottom);
        SetAnchorPreset(actorView, LayoutPreset.Wide);
        return actorPanel;
    }

    public void SetDimOpacity(float opacity)
    {
        _dimStyle.BackgroundColor = Color.Black.WithAlpha(Math.Clamp(opacity, 0f, 1f));
        _dimPanel.PanelOverride = _dimStyle;
    }

    public void ApplySceneState(DialogueSceneStateData state)
    {
        _sceneWindowVisible = state.ShowWindow;
        _sceneActorsVisible = state.ShowActors;
        _sceneDimVisible = state.ShowDim;
        UpdateSceneVisibility();
    }

    public void ApplyScene(DialogueSceneData scene, bool playEntrance = true)
    {
        _scene = scene;
        _layoutViewport = null;
        _effectiveWindowMargin = scene.WindowMargin;
        _actorFitScale = 1f;
        SetDimOpacity(scene.DimOpacity);
        SetCancelVisible(scene.AllowCancel);

        var actorWidth = MathF.Max(scene.ActorWidth, 1f);
        var actorHeight = MathF.Max(scene.ActorHeight, 1f);
        var actorGap = MathF.Max(scene.ActorGap, 0f);
        var actorOverlap = Math.Clamp(scene.ActorOverlap, 0f, actorHeight - 1f);
        var actorStageHeight = MathF.Max(1f, actorHeight - actorOverlap);
        var leftActorOffsetX = scene.LeftActorOffsetX;
        var rightActorOffsetX = scene.RightActorOffsetX;

        if (Math.Abs(leftActorOffsetX) < 0.01f && Math.Abs(rightActorOffsetX) < 0.01f)
        {
            var legacyActorBaseOffsetX = (actorWidth + actorGap) * 0.5f;
            leftActorOffsetX = -legacyActorBaseOffsetX + ResolveActorAlignmentOffset(scene.LeftActorAlignmentX, actorWidth);
            rightActorOffsetX = legacyActorBaseOffsetX + ResolveActorAlignmentOffset(scene.RightActorAlignmentX, actorWidth);
        }

        _baseActorWidth = actorWidth;
        _baseActorHeight = actorHeight;
        _baseActorOverlap = actorOverlap;
        _baseActorScale = MathF.Max(scene.ActorScale, 0.01f);
        _baseLeftActorOffsetX = leftActorOffsetX;
        _baseLeftActorOffsetY = scene.LeftActorOffsetY;
        _baseRightActorOffsetX = rightActorOffsetX;
        _baseRightActorOffsetY = scene.RightActorOffsetY;
        _baseActorWindowOverlap = MathF.Max(scene.ActorWindowOverlap, 0f);
        _baseActorStageOffsetY = scene.ActorStageOffsetY;

        _leftActorPanel.SetSize = new Vector2(actorWidth, actorHeight);
        _rightActorPanel.SetSize = new Vector2(actorWidth, actorHeight);
        _actorStage.MinSize = new Vector2(0f, actorStageHeight);
        SetMarginLeft(_actorStage, _effectiveWindowMargin);
        SetMarginRight(_actorStage, -_effectiveWindowMargin);
        _leftActorView.SetDialogueScale(_baseActorScale);
        _rightActorView.SetDialogueScale(_baseActorScale);
        _leftActorTargetOffsetX = leftActorOffsetX;
        _leftActorTargetOffsetY = scene.LeftActorOffsetY;
        _rightActorTargetOffsetX = rightActorOffsetX;
        _rightActorTargetOffsetY = scene.RightActorOffsetY;
        ApplyActorPosition(_leftActorPanel, _leftActorTargetOffsetX, _leftActorTargetOffsetY);
        ApplyActorPosition(_rightActorPanel, _rightActorTargetOffsetX, _rightActorTargetOffsetY);
        ApplyTypography(scene);
        InvalidateMeasure();

        _showActors = scene.ShowActors;
        _initiatorSide = scene.InitiatorSide;
        _npcSide = scene.NpcSide;
        _dimInactiveActors = scene.DimInactiveActors;
        // Keep the inactive portrait readable.  This field used to be treated as
        // an opacity in content, but it is a colour multiplier in SpriteView.
        _inactiveActorOpacity = Math.Clamp(scene.InactiveActorOpacity, 0.72f, 0.95f);
        if (playEntrance)
        {
            _panelEntranceElapsed = 0f;
            _dialoguePanel.ModulateSelfOverride = Color.White.WithAlpha(0f);
        }
        UpdateSceneVisibility();
    }

    public void SetActors(EntityUid? initiator, EntityUid? target, bool playEntrance = true)
    {
        ClearActors();

        if (!_showActors)
            return;

        AssignActor(_initiatorSide, initiator);
        AssignActor(_npcSide, target);

        if (playEntrance && _leftActorPanel.Visible)
        {
            BeginActorEntrance(DialogueActorSide.Left, 0f);
            _leftActorView.PlayEntrance(0f);
        }

        if (playEntrance && _rightActorPanel.Visible)
        {
            BeginActorEntrance(DialogueActorSide.Right, 0.08f);
            _rightActorView.PlayEntrance(0.08f);
        }
    }

    public void ClearActors()
    {
        _leftActorView.SetEntity((EntityUid?) null);
        _rightActorView.SetEntity((EntityUid?) null);
        _leftActorView.ResetPresentation();
        _rightActorView.ResetPresentation();
        _leftActorEntranceDelay = 0f;
        _rightActorEntranceDelay = 0f;
        _leftActorEntranceElapsed = ActorEntranceDuration;
        _rightActorEntranceElapsed = ActorEntranceDuration;
        _leftActorPanel.Visible = false;
        _rightActorPanel.Visible = false;
        UpdateSceneVisibility();
    }

    public void SetActiveSpeaker(DialogueActorSide activeSide)
    {
        if (!_showActors)
            return;

        if (!_dimInactiveActors)
        {
            _leftActorView.SetPresentation(Color.White);
            _rightActorView.SetPresentation(Color.White);
            return;
        }

        var active = Color.White;
        var inactiveBrightness = Math.Clamp(_inactiveActorOpacity, 0.72f, 0.95f);
        // Slightly cool the inactive actor instead of driving their sprite toward
        // black; this preserves the player's body, clothes and silhouette.
        var inactive = new Color(
            inactiveBrightness,
            MathF.Min(inactiveBrightness + 0.025f, 1f),
            MathF.Min(inactiveBrightness + 0.06f, 1f),
            1f);
        _leftActorView.SetPresentation(activeSide == DialogueActorSide.Left ? active : inactive);
        _rightActorView.SetPresentation(activeSide == DialogueActorSide.Right ? active : inactive);
    }

    public void SetSpeakerName(string speakerName)
    {
        _speakerLabel.Text = speakerName;
        _speakerPlate.Visible = !string.IsNullOrWhiteSpace(speakerName);
        _speakerLabel.Visible = _speakerPlate.Visible;
        UpdateHeaderVisibility();
    }

    public void SetLineType(DialogueLineType lineType)
    {
        _currentLineType = lineType;
        _currentBodyTextColor = lineType switch
        {
            DialogueLineType.Thought => ThoughtTextColor,
            DialogueLineType.Narration => NarrationTextColor,
            _ => DialogueTextColor,
        };

        ApplyBodyFont(_bodyBaseFontSize);
    }

    public void SetChoices(
        IReadOnlyList<DialogueChoiceOptionData> choices,
        Func<DialogueTextData, string> localize)
    {
        ClearChoiceButtons();
        _choicesVisible = false;
        _choicesDisabled = false;
        _choiceRevealElapsed = 0f;
        _choiceArea.Modulate = Color.Transparent;
        _choiceHint.Visible = false;
        _choiceHint.Text = string.Empty;

        if (choices.Count == 0)
        {
            _choiceArea.Visible = false;
            _choicePanel.Visible = false;
            InvalidateMeasure();
            return;
        }

        _choiceArea.Visible = true;
        _choicePanel.Visible = true;
        _choiceArea.VScroll = 0f;
        _choiceArea.VScrollTarget = 0f;

        for (var i = 0; i < choices.Count; i++)
        {
            var choiceIndex = choices[i].ChoiceIndex;
            var text = localize(choices[i].Text);
            var button = new DialogueChoiceButton(text, _choiceFont, i + 1, _choiceItalicFont, _choiceBoldFont, _choiceBoldItalicFont)
            {
                Disabled = true,
                MouseFilter = MouseFilterMode.Ignore,
                HorizontalExpand = true,
                MinHeight = ChoiceButtonMinHeight,
                StyleBoxOverride = ChoiceButtonNormalStyle
            };

            button.TextColor = ChoiceTextColor;
            var hovered = false;
            button.OnMouseEntered += _ =>
            {
                hovered = true;
                ApplyChoiceButtonStyle(button, hovered: true);
            };
            button.OnMouseExited += _ =>
            {
                hovered = false;
                ApplyChoiceButtonStyle(button, hovered: false);
            };
            button.OnButtonDown += _ => ApplyChoiceButtonStyle(button, hovered: true, pressed: true);
            button.OnButtonUp += _ => ApplyChoiceButtonStyle(button, hovered);
            button.OnPressed += _ => ChoiceSelected?.Invoke(choiceIndex);
            _choiceButtons.Add(button);
            _choiceList.AddChild(button);
        }

        if (_layoutViewport != null)
            UpdateChoiceButtonsWrapping();

        InvalidateMeasure();
    }

    public void SetChoicesVisible(bool visible)
    {
        if (visible && !_choicesVisible)
            _choiceRevealElapsed = 0f;

        _choicesVisible = visible;
        _choiceArea.Modulate = Color.White.WithAlpha(visible ? SmoothStep(_choiceRevealElapsed / ChoiceRevealDuration) : 0f);
        foreach (var button in _choiceButtons)
        {
            // Keep the complete list measured during speech, while preventing
            // interaction and tooltips until its reveal. This also avoids a layout jump.
            button.Disabled = !visible || _choicesDisabled;
            button.MouseFilter = visible ? MouseFilterMode.Stop : MouseFilterMode.Ignore;
            ApplyChoiceButtonStyle(button, hovered: false);
        }

        UpdateChoiceHint();
    }

    public void SetChoicesDisabled(bool disabled)
    {
        _choicesDisabled = disabled;
        foreach (var button in _choiceButtons)
        {
            button.Disabled = disabled || !_choicesVisible;
            ApplyChoiceButtonStyle(button, hovered: false);
        }
    }

    public void ClearChoices()
    {
        ClearChoiceButtons();
        _choicesVisible = false;
        _choicesDisabled = false;
        _choiceArea.Visible = false;
        _choicePanel.Visible = false;
        _choiceHint.Visible = false;
        _choiceHint.Text = string.Empty;
        InvalidateMeasure();
    }

    public string PrepareBodyText(string text)
    {
        // Preserve the entire line, including during typewriter playback. Long
        // speeches scroll instead of being shrunk or permanently truncated.
        ApplyBodyFont(_bodyBaseFontSize);
        _bodyScroll.VScroll = 0f;
        _bodyScroll.VScrollTarget = 0f;
        return text;
    }

    public void SetBodyText(string text, string? layoutText = null)
    {
        var full = layoutText ?? text;
        var message = DialogueTextFormatter.FormatDialogue(full, _currentLineType, out var totalVisible);
        _bodyLabel.SetRevealedMessage(message, $"legacy:{(int)_currentLineType}:{full}", totalVisible, text.Length, _currentBodyTextColor);
    }

    public void SetBodyMessage(FormattedMessage message, string cacheKey, int totalVisibleCharacters, int visibleCharacters)
    {
        _bodyLabel.SetRevealedMessage(message, cacheKey, totalVisibleCharacters, visibleCharacters, _currentBodyTextColor);
    }

    public void SetContinueVisible(bool visible)
    {
        _continueButton.Visible = visible;
        _continueButton.Disabled = false;

        if (!visible)
            _continueShimmerTime = 0f;
    }

    public void SetContinueText(string text)
    {
        _continueButton.Text = text;
    }

    public void SetCancelVisible(bool visible)
    {
        _cancelButton.Visible = visible;
        _cancelButton.Disabled = false;
        _cancelHovered = false;
        ApplyCancelButtonStyle(hovered: false);
        UpdateHeaderVisibility();
    }

    public void SetCancelDisabled(bool disabled)
    {
        _cancelButton.Disabled = disabled;
        ApplyCancelButtonStyle(_cancelHovered);
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        if (!args.Handled
            && args.Function == EngineKeyFunctions.EscapeMenu
            && _cancelButton.Visible
            && !_cancelButton.Disabled)
        {
            CancelPressed?.Invoke();
            args.Handle();
            return;
        }

        base.KeyBindDown(args);
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        if (_layoutViewport is { } viewport && _layoutHasChoices != _choicePanel.Visible)
            UpdateDialogueBounds(viewport);
        UpdatePanelResize(args.DeltaSeconds);
        UpdateActorEntrances(args.DeltaSeconds);
        if (_choicesVisible)
        {
            _choiceRevealElapsed = MathF.Min(ChoiceRevealDuration, _choiceRevealElapsed + args.DeltaSeconds);
            _choiceArea.Modulate = Color.White.WithAlpha(SmoothStep(_choiceRevealElapsed / ChoiceRevealDuration));
        }
        UpdateChoiceHint();

        if (_panelEntranceElapsed < PanelEntranceDuration)
        {
            _panelEntranceElapsed = MathF.Min(PanelEntranceDuration, _panelEntranceElapsed + args.DeltaSeconds);
            var progress = SmoothStep(_panelEntranceElapsed / PanelEntranceDuration);
            _dialoguePanel.ModulateSelfOverride = Color.White.WithAlpha(progress);
        }

        if (!_continueButton.Visible || _continueButton.Disabled)
            return;

        _continueShimmerTime += args.DeltaSeconds;
        var shimmer = 0.5f + MathF.Sin(_continueShimmerTime * 4.2f) * 0.5f;
        _continueButton.Label.FontColorOverride = LerpColor(AccentGold, Color.White, shimmer * 0.65f);
    }

    private void AssignActor(DialogueActorSide side, EntityUid? entity)
    {
        if (entity == null || entity == EntityUid.Invalid)
            return;

        switch (side)
        {
            case DialogueActorSide.Left:
                _leftActorView.SetEntity(entity);
                _leftActorPanel.Visible = true;
                break;
            case DialogueActorSide.Right:
                _rightActorView.SetEntity(entity);
                _rightActorPanel.Visible = true;
                break;
        }
    }

    private void BeginActorEntrance(DialogueActorSide side, float delay)
    {
        var entranceDistance = ActorEntranceDistance * _actorFitScale;
        switch (side)
        {
            case DialogueActorSide.Left:
                _leftActorEntranceDelay = MathF.Max(delay, 0f);
                _leftActorEntranceElapsed = 0f;
                ApplyActorPosition(
                    _leftActorPanel,
                    _leftActorTargetOffsetX - entranceDistance,
                    _leftActorTargetOffsetY);
                break;
            case DialogueActorSide.Right:
                _rightActorEntranceDelay = MathF.Max(delay, 0f);
                _rightActorEntranceElapsed = 0f;
                ApplyActorPosition(
                    _rightActorPanel,
                    _rightActorTargetOffsetX + entranceDistance,
                    _rightActorTargetOffsetY);
                break;
        }
    }

    private void UpdateActorEntrances(float frameTime)
    {
        UpdateActorEntrance(
            _leftActorPanel,
            _leftActorTargetOffsetX,
            _leftActorTargetOffsetY,
            -1f,
            _actorFitScale,
            ref _leftActorEntranceDelay,
            ref _leftActorEntranceElapsed,
            frameTime);
        UpdateActorEntrance(
            _rightActorPanel,
            _rightActorTargetOffsetX,
            _rightActorTargetOffsetY,
            1f,
            _actorFitScale,
            ref _rightActorEntranceDelay,
            ref _rightActorEntranceElapsed,
            frameTime);
    }

    private static void UpdateActorEntrance(
        Control actorPanel,
        float targetOffsetX,
        float targetOffsetY,
        float entryDirection,
        float actorFitScale,
        ref float delay,
        ref float elapsed,
        float frameTime)
    {
        if (!actorPanel.Visible || elapsed >= ActorEntranceDuration)
            return;

        if (delay > 0f)
        {
            delay = MathF.Max(0f, delay - frameTime);
            return;
        }

        elapsed = MathF.Min(ActorEntranceDuration, elapsed + frameTime);
        var progress = SmoothStep(elapsed / ActorEntranceDuration);
        var offsetX = targetOffsetX + entryDirection * ActorEntranceDistance * actorFitScale * (1f - progress);
        ApplyActorPosition(actorPanel, offsetX, targetOffsetY);
    }

    private void ApplyCurrentActorPosition(
        Control actorPanel,
        float targetOffsetX,
        float targetOffsetY,
        float entryDirection,
        float delay,
        float elapsed)
    {
        var offsetX = targetOffsetX;
        if (elapsed < ActorEntranceDuration)
        {
            var progress = delay > 0f ? 0f : SmoothStep(elapsed / ActorEntranceDuration);
            offsetX = targetOffsetX + entryDirection * ActorEntranceDistance * _actorFitScale * (1f - progress);
        }

        ApplyActorPosition(actorPanel, offsetX, targetOffsetY);
    }

    private static void ApplyActorPosition(Control actorPanel, float offsetX, float offsetY)
    {
        var size = actorPanel.SetSize;
        SetMarginLeft(actorPanel, offsetX - size.X * 0.5f);
        SetMarginRight(actorPanel, offsetX + size.X * 0.5f);
        SetMarginTop(actorPanel, -offsetY - size.Y);
        SetMarginBottom(actorPanel, -offsetY);
    }

    private void ApplyDialoguePosition(DialogueWindowAnchor anchor, float windowMargin, Vector2 dialogueSize)
    {
        var halfWidth = dialogueSize.X * 0.5f;

        switch (anchor)
        {
            case DialogueWindowAnchor.BottomLeft:
                SetAnchorPreset(_dialoguePanel, LayoutPreset.BottomLeft);
                SetMarginLeft(_dialoguePanel, windowMargin);
                SetMarginRight(_dialoguePanel, windowMargin + dialogueSize.X);
                break;
            case DialogueWindowAnchor.BottomCenter:
                SetAnchorPreset(_dialoguePanel, LayoutPreset.CenterBottom);
                SetMarginLeft(_dialoguePanel, -halfWidth);
                SetMarginRight(_dialoguePanel, halfWidth);
                break;
            case DialogueWindowAnchor.BottomRight:
                SetAnchorPreset(_dialoguePanel, LayoutPreset.BottomRight);
                SetMarginLeft(_dialoguePanel, -(windowMargin + dialogueSize.X));
                SetMarginRight(_dialoguePanel, -windowMargin);
                break;
        }

        SetMarginTop(_dialoguePanel, -(windowMargin + dialogueSize.Y));
        SetMarginBottom(_dialoguePanel, -windowMargin);
    }

    private static float ResolveActorAlignmentOffset(float alignmentX, float actorWidth)
    {
        return (Math.Clamp(alignmentX, 0f, 1f) - 0.5f) * actorWidth;
    }

    private static float SmoothStep(float value)
    {
        var t = Math.Clamp(value, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static Color LerpColor(Color from, Color to, float progress)
    {
        var t = Math.Clamp(progress, 0f, 1f);
        return new Color(
            from.R + (to.R - from.R) * t,
            from.G + (to.G - from.G) * t,
            from.B + (to.B - from.B) * t,
            from.A + (to.A - from.A) * t);
    }

    private void UpdateSceneVisibility()
    {
        _dimPanel.Visible = _sceneDimVisible;
        _dialoguePanel.Visible = _sceneWindowVisible;
        _actorStage.Visible = _showActors && _sceneActorsVisible;
    }

    private void UpdateHeaderVisibility()
    {
        _header.Visible = _speakerPlate.Visible || _cancelButton.Visible;
        _headerSpacer.Visible = !_speakerPlate.Visible;
    }

    private void HandleDialoguePanelKeyBindDown(GUIBoundKeyEventArgs args)
    {
        if (args.Handled || args.Function != EngineKeyFunctions.UIClick)
            return;

        // Buttons stop mouse propagation themselves.  Every other part of the frame
        // completes the typewriter effect, without advancing the dialogue afterwards.
        TextAreaPressed?.Invoke();
        args.Handle();
    }

    /// <summary>
    /// Adds a restrained cinema-like falloff without hiding the map entirely.
    /// </summary>
    private sealed class DialogueVignetteControl : Control
    {
        public DialogueVignetteControl()
        {
            MouseFilter = MouseFilterMode.Ignore;
            RectClipContent = true;
        }

        protected override void Draw(DrawingHandleScreen handle)
        {
            var size = PixelSize;
            if (size.X <= 0f || size.Y <= 0f)
                return;

            const int bands = 7;
            var bandHeight = MathF.Max(1f, size.Y * 0.055f);

            for (var i = 0; i < bands; i++)
            {
                var alpha = 0.028f + (bands - i) * 0.012f;
                var offset = i * bandHeight;
                handle.DrawRect(UIBox2.FromDimensions(new Vector2(0f, offset), new Vector2(size.X, bandHeight)), Color.Black.WithAlpha(alpha));
                handle.DrawRect(UIBox2.FromDimensions(new Vector2(0f, size.Y - offset - bandHeight), new Vector2(size.X, bandHeight)), Color.Black.WithAlpha(alpha));
            }
        }
    }

    private sealed class DialoguePortraitView : SpriteView
    {
        private const float EntranceDuration = 0.32f;
        private const float PresentationLerpSpeed = 10f;
        private const float EntranceScale = 0.9f;

        private float _dialogueScale = 10f;
        private float _entranceElapsed = EntranceDuration;
        private float _entranceDelay;
        private Color _currentTint = Color.White;
        private Color _targetTint = Color.White;
        private Color _entranceStartTint = Color.White;

        public void SetDialogueScale(float scale)
        {
            _dialogueScale = MathF.Max(scale, 0.01f);

            if (_entranceElapsed >= EntranceDuration && _entranceDelay <= 0f)
                Scale = new Vector2(_dialogueScale, _dialogueScale);
        }

        public void SetPresentation(Color tint)
        {
            _targetTint = tint;

            // Apply speaker dimming immediately once the entrance animation has
            // completed. Otherwise a new line briefly renders the previous
            // tint before the presentation lerp catches up.
            if (_entranceElapsed >= EntranceDuration && _entranceDelay <= 0f)
            {
                _currentTint = tint;
                ModulateSelfOverride = tint;
            }
        }

        public void PlayEntrance(float delay)
        {
            _entranceDelay = MathF.Max(delay, 0f);
            _entranceElapsed = 0f;
            _entranceStartTint = _targetTint.WithAlpha(0f);
            _currentTint = _entranceStartTint;
            Scale = new Vector2(_dialogueScale * EntranceScale, _dialogueScale * EntranceScale);
            ModulateSelfOverride = _currentTint;
        }

        public void ResetPresentation()
        {
            _entranceDelay = 0f;
            _entranceElapsed = EntranceDuration;
            _currentTint = Color.White;
            _targetTint = Color.White;
            _entranceStartTint = Color.White;
            Scale = new Vector2(_dialogueScale, _dialogueScale);
            ModulateSelfOverride = Color.White;
        }

        protected override void FrameUpdate(FrameEventArgs args)
        {
            base.FrameUpdate(args);

            if (_entranceDelay > 0f)
            {
                _entranceDelay = MathF.Max(0f, _entranceDelay - args.DeltaSeconds);
                return;
            }

            if (_entranceElapsed < EntranceDuration)
            {
                _entranceElapsed = MathF.Min(EntranceDuration, _entranceElapsed + args.DeltaSeconds);
                var progress = SmoothStep(_entranceElapsed / EntranceDuration);
                _currentTint = LerpColor(_entranceStartTint, _targetTint, progress);
                var scale = _dialogueScale * (EntranceScale + (1f - EntranceScale) * progress);
                Scale = new Vector2(scale, scale);
            }
            else
            {
                _currentTint = LerpColor(
                    _currentTint,
                    _targetTint,
                    Math.Clamp(args.DeltaSeconds * PresentationLerpSpeed, 0f, 1f));
            }

            ModulateSelfOverride = _currentTint;
        }

        protected override void Draw(IRenderHandle renderHandle)
        {
            ForcePortraitLayersUnshaded();
            base.Draw(renderHandle);
        }

        private void ForcePortraitLayersUnshaded()
        {
            if (Entity?.Owner is not { } uid
                || !EntMan.HasComponent<DialoguePreviewMarkerComponent>(uid))
            {
                return;
            }

            var sprite = Sprite;
            if (sprite == null)
                return;

            var sprites = EntMan.System<SpriteSystem>();
            List<int>? displacementLayers = null;

            for (var i = 0; i < sprite.AllLayers.Count(); i++)
            {
                if (!sprites.TryGetLayer((uid, sprite), i, out var layer, false)
                    || layer.ShaderPrototype == "unshaded")
                {
                    continue;
                }

                if (layer.CopyToShaderParameters != null)
                {
                    displacementLayers ??= new List<int>();
                    displacementLayers.Add(i);
                    continue;
                }

                if (layer.ShaderPrototype == "DisplacedStencilDraw")
                {
                    sprite.LayerSetShader(i, "unshaded");
                    continue;
                }

                sprite.LayerSetShader(i, "unshaded");
            }

            if (displacementLayers == null)
                return;

            for (var i = displacementLayers.Count - 1; i >= 0; i--)
            {
                sprites.RemoveLayer((uid, sprite), displacementLayers[i]);
            }
        }
    }

    private void ApplyTypography(DialogueSceneData scene)
    {
        _speakerFont = _resourceCache.GetFont(SpeakerFontPath, Math.Max(scene.SpeakerFontSize, 8));
        _continueFont = _resourceCache.GetFont(ContinueFontPath, Math.Max(scene.ContinueFontSize, 8));
        _bodyBaseFontSize = Math.Max(scene.BodyFontSize, 8);
        var choiceFontSize = Math.Max(scene.BodyFontSize - 2, 14);
        _choiceFont = _resourceCache.GetFont(BodyFontPath, choiceFontSize);
        _choiceItalicFont = _resourceCache.GetFont(BodyItalicFontPath, choiceFontSize);
        _choiceBoldFont = _resourceCache.GetFont(BodyBoldFontPath, choiceFontSize);
        _choiceBoldItalicFont = _resourceCache.GetFont(BodyBoldItalicFontPath, choiceFontSize);

        _speakerLabel.FontOverride = _speakerFont;
        _continueButton.Label.FontOverride = _continueFont;
        ApplyBodyFont(_bodyBaseFontSize);
    }

    private void ApplyBodyFont(int fontSize)
    {
        var clamped = Math.Max(fontSize, 8);
        var regular = _resourceCache.GetFont(BodyFontPath, clamped);
        var italic = _resourceCache.GetFont(BodyItalicFontPath, clamped);
        var bold = _resourceCache.GetFont(BodyBoldFontPath, clamped);
        var boldItalic = _resourceCache.GetFont(BodyBoldItalicFontPath, clamped);
        _bodyLabel.SetFonts(regular, italic, bold, boldItalic, baseItalic: _currentLineType != DialogueLineType.Speech);
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        if (_layoutViewport == null
            && float.IsFinite(availableSize.X)
            && float.IsFinite(availableSize.Y)
            && availableSize.X > 0f
            && availableSize.Y > 0f)
        {
            UpdateDialogueBounds(availableSize);
        }

        base.MeasureOverride(availableSize);
        return Vector2.Zero;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        // Size is assigned after ArrangeOverride. Use the incoming viewport so
        // children receive their final bounds on the same layout pass.
        var boundsChanged = UpdateDialogueBounds(finalSize);
        UpdateChoiceButtonsWrapping();
        if (boundsChanged || !_dialoguePanel.IsMeasureValid || !_actorStage.IsMeasureValid)
            base.MeasureOverride(finalSize);

        var result = base.ArrangeOverride(finalSize);
        UpdateChoiceHint();
        return result;
    }

    protected override void UIScaleChanged()
    {
        base.UIScaleChanged();
        _layoutViewport = null;
        InvalidateMeasure();
        InvalidateArrange();
    }

    private static void ResetWideLayout(Control control)
    {
        SetAnchorLeft(control, 0f);
        SetAnchorTop(control, 0f);
        SetAnchorRight(control, 1f);
        SetAnchorBottom(control, 1f);
        SetMarginLeft(control, 0f);
        SetMarginTop(control, 0f);
        SetMarginRight(control, 0f);
        SetMarginBottom(control, 0f);
    }

    private static void ComputeDialogueLayoutMetrics(
        Vector2 viewport,
        DialogueSceneData scene,
        bool hasChoices,
        out float effectiveWindowMargin,
        out float contentMargin,
        out float panelWidth,
        out bool stacked,
        out float targetHeight)
    {
        var compactViewport = viewport.X < 1200f || viewport.Y < 800f;
        effectiveWindowMargin = compactViewport
            ? MathF.Min(scene.WindowMargin, MathF.Max(14f, MathF.Min(viewport.X, viewport.Y) * 0.028f))
            : scene.WindowMargin;
        contentMargin = viewport.X < 1100f || viewport.Y < 760f
            ? 18f
            : viewport.X < 1300f || viewport.Y < 860f
                ? 24f
                : DialogueContentMargin;
        var baseHeight = MathF.Max(scene.WindowMinHeight, scene.WindowMaxHeight);
        panelWidth = MathF.Min(scene.WindowWidth, MathF.Max(1f, viewport.X - effectiveWindowMargin * 2f));
        stacked = panelWidth < ChoiceColumnsMinWidth;
        var choiceHeight = stacked
            ? Math.Clamp(viewport.Y * 0.62f, 320f, 460f)
            : Math.Clamp(viewport.Y * 0.44f, 300f, 430f);
        var requestedHeight = hasChoices ? MathF.Max(baseHeight, choiceHeight) : baseHeight;
        targetHeight = MathF.Min(requestedHeight, MathF.Max(1f, viewport.Y - effectiveWindowMargin * 2f));
    }

    private bool UpdateDialogueBounds(Vector2 viewport)
    {
        if (_scene is not { } scene)
            return false;

        var hasChoices = _choicePanel.Visible;
        // UI-scale conversion can introduce sub-pixel roundoff between measure
        // and arrange. It must not cancel or restart a height transition.
        var sameViewport = _layoutViewport is { } previousViewport && previousViewport.EqualsApprox(viewport, 0.01f);
        if (sameViewport && _layoutHasChoices == hasChoices)
            return false;

        // A new scene or a viewport resize must fit immediately. Only changes
        // within an already visible dialogue animate from its current height.
        var animateResize = sameViewport && _dialoguePanel.VisibleInTree;
        _layoutViewport = viewport;
        _layoutHasChoices = hasChoices;
        ComputeDialogueLayoutMetrics(
            viewport,
            scene,
            hasChoices,
            out var effectiveWindowMargin,
            out var contentMargin,
            out var width,
            out var stacked,
            out var height);
        _effectiveWindowMargin = effectiveWindowMargin;

        var marginThickness = new Thickness(contentMargin);
        if (_dialogueContent.Margin != marginThickness)
            _dialogueContent.Margin = marginThickness;

        _choiceHint.Visible = false;
        _choiceHint.Text = string.Empty;

        ResetWideLayout(_bodyScroll);
        ResetWideLayout(_choicePanel);
        _choicePanel.PanelOverride = stacked ? ChoicePanelStackedStyle : ChoicePanelSideStyle;
        if (hasChoices)
        {
            if (stacked)
            {
                SetAnchorBottom(_bodyScroll, StackedBodyShare);
                SetMarginBottom(_bodyScroll, -StackedRowGap * 0.5f);
                SetAnchorTop(_choicePanel, StackedBodyShare);
                SetMarginTop(_choicePanel, StackedRowGap * 0.5f);
            }
            else
            {
                SetAnchorRight(_bodyScroll, ConversationBodyShare);
                SetMarginRight(_bodyScroll, -ConversationColumnGap * 0.5f);
                SetAnchorLeft(_choicePanel, ConversationBodyShare);
                SetMarginLeft(_choicePanel, ConversationColumnGap * 0.5f);
            }
        }

        _conversationColumns.InvalidateMeasure();
        _conversationColumns.InvalidateArrange();

        // Keep the footer's slot throughout ordinary speech, including while
        // its indicator is hidden, so finishing the typewriter cannot move text.
        _footer.Visible = !hasChoices;
        // Reserve a viewport-based space for a choice step before the answers
        // appear. Counts, wrapping and typewriter updates never resize it.
        // Ordinary speech retains the scene's compact authored dimensions.
        _panelResizeStartHeight = _dialoguePanel.SetHeight;
        _panelResizeTargetHeight = height;
        _panelResizeElapsed = animateResize && float.IsFinite(_panelResizeStartHeight) && _panelResizeStartHeight != height
            ? 0f
            : PanelResizeDuration;
        ApplyDialogueSize(width, _panelResizeElapsed < PanelResizeDuration ? _panelResizeStartHeight : height);
        UpdateChoiceButtonsWrapping();
        return true;
    }

    private void UpdateChoiceButtonsWrapping()
    {
        if (_choiceButtons.Count == 0 || _layoutViewport is not { } viewport || _scene is not { } scene)
            return;

        ComputeDialogueLayoutMetrics(
            viewport,
            scene,
            hasChoices: true,
            out _,
            out var contentMargin,
            out var panelWidth,
            out var stacked,
            out var targetHeight);

        var innerWidth = MathF.Max(1f, panelWidth - contentMargin * 2f);
        var choiceButtonWidth = stacked
            ? innerWidth - ChoiceScrollbarAndListInset
            : innerWidth * (1f - ConversationBodyShare)
              - ConversationColumnGap * 0.5f
              - ChoicePanelSideLeftPadding
              - ChoiceScrollbarAndListInset;
        choiceButtonWidth = MathF.Max(60f, choiceButtonWidth);

        var columnsHeight = MathF.Max(
            1f,
            targetHeight - contentMargin * 2f - (_header.Visible ? SpeakerPlateHeight + DialogueContentSeparation : 0f));
        var estimatedChoiceAreaHeight = (stacked
            ? columnsHeight * (1f - StackedBodyShare) - StackedRowGap * 0.5f - ChoicePanelStackedTopPadding
            : columnsHeight) - ChoiceSectionHeaderHeight;
        var maxChoiceLines = estimatedChoiceAreaHeight < 165f ? 2 : 3;
        var maxTooltipWidth = Math.Clamp(viewport.X * 0.45f, 260f, 480f);
        var uiScale = MathF.Max(UIScale, 0.5f);

        foreach (var button in _choiceButtons)
        {
            button.UpdateWrappingLayout(choiceButtonWidth, uiScale, maxChoiceLines, maxTooltipWidth);
        }
    }

    private void UpdatePanelResize(float deltaSeconds)
    {
        if (_panelResizeElapsed >= PanelResizeDuration)
            return;

        _panelResizeElapsed = MathF.Min(PanelResizeDuration, _panelResizeElapsed + deltaSeconds);
        var height = _panelResizeElapsed >= PanelResizeDuration
            ? _panelResizeTargetHeight
            : MathHelper.Lerp(_panelResizeStartHeight, _panelResizeTargetHeight, SmoothStep(_panelResizeElapsed / PanelResizeDuration));
        ApplyDialogueSize(_dialoguePanel.SetWidth, height);
    }

    private void ApplyDialogueSize(float width, float height)
    {
        if (_scene is not { } scene)
            return;

        var size = new Vector2(width, height);
        _dialoguePanel.MinSize = size;
        _dialoguePanel.MaxSize = size;
        _dialoguePanel.SetSize = size;
        ApplyDialoguePosition(scene.WindowAnchor, _effectiveWindowMargin, size);

        var actorFitScale = _actorFitScale;
        var viewport = _layoutViewport;
        if (viewport is { } layoutViewport)
        {
            var availableAbove = layoutViewport.Y - (_effectiveWindowMargin + height);
            // Leave room below the top HUD bar (~52px on DefaultGameScreen) on compact viewports.
            var topClearance = layoutViewport.Y < 900f ? 48f : 16f;
            var heightScale = (availableAbove + _baseActorWindowOverlap - topClearance)
                / MathF.Max(1f, _baseActorHeight - _baseActorOverlap + MathF.Max(0f, _baseActorStageOffsetY));
            var baseHalfSpan = MathF.Max(MathF.Abs(_baseLeftActorOffsetX), MathF.Abs(_baseRightActorOffsetX))
                + _baseActorWidth * 0.5f;
            var widthScale = MathF.Max(1f, layoutViewport.X - 24f) / MathF.Max(1f, baseHalfSpan * 2f);
            actorFitScale = Math.Clamp(MathF.Min(heightScale, widthScale), 0.32f, 1.0f);
        }

        _actorFitScale = actorFitScale;

        var scaledActorWidth = MathF.Max(1f, _baseActorWidth * actorFitScale);
        var scaledActorHeight = MathF.Max(1f, _baseActorHeight * actorFitScale);
        var scaledActorStageHeight = MathF.Max(1f, (_baseActorHeight - _baseActorOverlap) * actorFitScale);
        var scaledActorWindowOverlap = _baseActorWindowOverlap * actorFitScale;
        var scaledActorStageOffsetY = _baseActorStageOffsetY * actorFitScale;

        _leftActorPanel.SetSize = new Vector2(scaledActorWidth, scaledActorHeight);
        _rightActorPanel.SetSize = new Vector2(scaledActorWidth, scaledActorHeight);
        _actorStage.MinSize = new Vector2(0f, scaledActorStageHeight);
        _leftActorView.SetDialogueScale(_baseActorScale * actorFitScale);
        _rightActorView.SetDialogueScale(_baseActorScale * actorFitScale);

        var leftTargetX = _baseLeftActorOffsetX * actorFitScale;
        var rightTargetX = _baseRightActorOffsetX * actorFitScale;
        if (viewport is { } boundsViewport)
        {
            var maxOffsetX = MathF.Max(0f, (boundsViewport.X - scaledActorWidth) * 0.5f);
            leftTargetX = Math.Clamp(leftTargetX, -maxOffsetX, maxOffsetX);
            rightTargetX = Math.Clamp(rightTargetX, -maxOffsetX, maxOffsetX);
        }

        _leftActorTargetOffsetX = leftTargetX;
        _leftActorTargetOffsetY = _baseLeftActorOffsetY * actorFitScale;
        _rightActorTargetOffsetX = rightTargetX;
        _rightActorTargetOffsetY = _baseRightActorOffsetY * actorFitScale;

        ApplyCurrentActorPosition(
            _leftActorPanel,
            _leftActorTargetOffsetX,
            _leftActorTargetOffsetY,
            -1f,
            _leftActorEntranceDelay,
            _leftActorEntranceElapsed);
        ApplyCurrentActorPosition(
            _rightActorPanel,
            _rightActorTargetOffsetX,
            _rightActorTargetOffsetY,
            1f,
            _rightActorEntranceDelay,
            _rightActorEntranceElapsed);

        // Keep portraits attached to the top of the dialogue as the frame grows.
        var actorBottomOffset = MathF.Max(_effectiveWindowMargin + height - scaledActorWindowOverlap, 0f);
        var stageTopMargin = -(scaledActorStageHeight + actorBottomOffset) + scaledActorStageOffsetY;
        var stageBottomMargin = -actorBottomOffset - scaledActorStageOffsetY;
        if (viewport is { } verticalViewport && verticalViewport.Y + stageTopMargin < 0f)
        {
            var topOvershoot = -(verticalViewport.Y + stageTopMargin);
            stageTopMargin += topOvershoot;
            stageBottomMargin += topOvershoot;
        }

        SetMarginLeft(_actorStage, _effectiveWindowMargin);
        SetMarginRight(_actorStage, -_effectiveWindowMargin);
        SetMarginTop(_actorStage, stageTopMargin);
        SetMarginBottom(_actorStage, stageBottomMargin);
    }

    private void UpdateChoiceHint()
    {
        var overflowing = _choiceButtons.Count > 0
                          && _choicesVisible
                          && _choiceArea.Height > 0f
                          && _choiceList.Height > _choiceArea.Height + 1f;
        if (_choiceHint.Visible != overflowing)
        {
            _choiceHint.Visible = overflowing;
            _choiceHint.Text = overflowing ? Loc.GetString("heretek-dialogue-ui-scroll-responses") : string.Empty;
        }
    }

    private static StyleBoxFlat CreateChoiceButtonStyle(
        Color background,
        Color border)
    {
        return new StyleBoxFlat
        {
            BackgroundColor = background,
            BorderColor = border,
            BorderThickness = new Thickness(3f, 0f, 0f, 0f),
            ContentMarginLeftOverride = 14f,
            ContentMarginRightOverride = 14f,
            ContentMarginTopOverride = 4f,
            ContentMarginBottomOverride = 4f
        };
    }

    private static void ApplyChoiceButtonStyle(DialogueChoiceButton button, bool hovered, bool pressed = false)
    {
        button.StyleBoxOverride = button.Disabled
            ? ChoiceButtonDisabledStyle
            : pressed ? ChoiceButtonPressedStyle
            : hovered ? ChoiceButtonHoverStyle
            : ChoiceButtonNormalStyle;
        button.TextColor = button.Disabled ? ChoiceDisabledTextColor : ChoiceTextColor;
    }

    private void ApplyContinueButtonStyle(bool hovered)
    {
        _continueButton.StyleBoxOverride = ContinueIndicatorStyle;
    }

    private void ApplyCancelButtonStyle(bool hovered, bool pressed = false)
    {
        if (_cancelButton.Disabled)
        {
            _cancelButton.StyleBoxOverride = CancelButtonStyle;
            _cancelIcon.ModulateSelfOverride = CancelIconDisabledColor;
            return;
        }

        _cancelButton.StyleBoxOverride = pressed
            ? CancelButtonPressedStyle
            : hovered
                ? CancelButtonHoverStyle
                : CancelButtonStyle;
        _cancelIcon.ModulateSelfOverride = pressed
            ? CancelIconPressedColor
            : hovered
                ? CancelIconHoverColor
                : CancelIconNormalColor;
    }

    private void ClearChoiceButtons()
    {
        foreach (var button in _choiceButtons)
        {
            button.Orphan();
        }

        _choiceButtons.Clear();
    }

}
