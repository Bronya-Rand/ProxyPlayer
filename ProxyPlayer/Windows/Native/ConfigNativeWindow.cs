using System;
using System.Diagnostics.CodeAnalysis;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.BaseTypes;
using KamiToolKit.Enums;
using KamiToolKit.Nodes;
using ProxyPlayer.Models;

namespace ProxyPlayer.Windows.Native;

public sealed class ConfigNativeWindow : NativeAddon
{
    private readonly Configuration configuration;

    [SetsRequiredMembers]
    public ConfigNativeWindow(Plugin plugin)
    {
        Title = "ProxyPlayer Configuration";
        InternalName = "ProxyPlayerConfig";

        configuration = plugin.Configuration;
    }

    protected override unsafe void OnSetup(AtkUnitBase* addon, Span<AtkValue> atkValueSpan)
    {
        base.OnSetup(addon, atkValueSpan);
        SetWindowSize(300, 200);

        new VerticalListNode // Main
        {
            Position = ContentStartPosition,
            Size = ContentSize,
            FitWidth = true,
            Height = 22f,
            ItemSpacing = 5f,
            InitialNodes =
            [
                new HorizontalFlexNode // Body
                {
                    Height = 22f,
                    AlignmentFlags = FlexFlags.FitWidth | FlexFlags.FitHeight | FlexFlags.CenterHorizontally,
                    InitialNodes =
                    [
                        new TextNode
                        {
                            String = "Player Layout"
                        },
                        new DropDownNode<DisplayLayout> // Display Layout
                        {
                            NavIndex = 1,
                            NavDown = 3,
                            Width = ContentSize.X,
                            GetLabelFunction = layout => layout.ToFriendlyString(),
                            Options = [.. Enum.GetValues<DisplayLayout>()],
                            SelectedOption = configuration.PlayerDisplayLayout,
                            OnOptionSelected = SetDisplayLayout,
                            TextTooltip = "Set the player layout that ProxyPlayer should use when the window is open."
                        }
                    ]
                },
                new HorizontalFlexNode
                {
                    Height = 22f,
                    AlignmentFlags = FlexFlags.FitWidth | FlexFlags.FitHeight | FlexFlags.CenterHorizontally,
                    InitialNodes =
                        [
                            new TextNode
                            {
                                String = "Opacity"
                            },
                            new FloatSliderNode
                            {
                                NavIndex = 3,
                                NavDown = 5,
                                NavUp = 1,
                                Width = ContentSize.X,
                                Height = 22f,
                                TextTooltip = "Controls the opacity of the window.",
                                Min = 20f,
                                Max = 100f,
                                Step = 0.1f,
                                Value = configuration.NativeWindowOpacity,
                                OnValueChanged = value =>
                                {
                                    configuration.NativeWindowOpacity = value;
                                    configuration.Save(); 
                                }
                            },
                        ]
                },
                new CheckboxNode // KTK Toggle
                {
                    String = "Use Native UI over ImGui",
                    NavIndex = 3,
                    NavUp = 1,
                    Width = ContentSize.X,
                    Height = 22f,
                    TextTooltip = "Toggle the use of Native UI over ImGui in ProxyPlayer.",
                    IsChecked = configuration.UseNative,
                    OnClick = value =>
                    {
                        configuration.UseNative = value;
                        configuration.Save();
                    }
                },
                new CheckboxNode // Escape
                {
                    String = "Close player with Escape",
                    Width = ContentSize.X,
                    Height = 22f,
                    TextTooltip = "When off, pressing Escape no longer closes the player window.",
                    IsChecked = configuration.CloseOnEscape,
                    OnClick = value =>
                    {
                        configuration.CloseOnEscape = value;
                        configuration.Save();
                    }
                },
                new CheckboxNode // Reopen
                {
                    String = "Reopen after cutscenes/zoning",
                    Width = ContentSize.X,
                    Height = 22f,
                    TextTooltip = "The game closes native windows when it hides the UI (cutscenes, zone changes). "
                                  + "When on, the player reopens afterwards.",
                    IsChecked = configuration.ReopenAfterHide,
                    OnClick = value =>
                    {
                        configuration.ReopenAfterHide = value;
                        configuration.Save();
                    }
                }
            ]
        }.AttachNode(this);
    }

    private void SetDisplayLayout(DisplayLayout layout)
    {
        configuration.PlayerDisplayLayout = layout;
        configuration.Save();
    }
}
