#nullable enable
using System;
using DirectConnectIP.Helpers;
using DirectConnectIP.Localization;
using Godot;

namespace DirectConnectIP.Screens;

public partial class HostModeSelectScreen(Action onModeSelectedAndContinue) : DirectUiScreen
{
    private SfxButton _cancelBtn = null!;

    protected override Vector2 PanelSize => new(480, 450);
    protected override int VBoxSeparation => 20;
    protected override Control InitialFocusedControl => _cancelBtn;

    protected override void BuildUi()
    {
        var titleLabel = CreateTitleLabel(LocTexts.TitleHostMode);
        titleLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        titleLabel.HorizontalAlignment = HorizontalAlignment.Center; 
        titleLabel.CustomMinimumSize = new Vector2(0, 40);
        Vbox.AddChild(titleLabel);

        var btnContainer = CreateVBoxContainer(20);
        Vbox.AddChild(btnContainer);

        var steamPlatform = ModEntry.Config.IsSteamAvailable;
        var steamBtn = CreateButton(
            steamPlatform ? LocTexts.BtnSteam : $"{LocTexts.BtnSteam} (N/A)", 
            new Color(0.2f, 0.4f, 0.7f), new Vector2(300, 60));
        steamBtn.Name = "BtnSteam";
        steamBtn.Pressed += () =>
        {
            if (!steamPlatform) return;
            HostModeSettings.CurrentMode = HostMode.Steam;
            onModeSelectedAndContinue.Invoke();
            Callable.From(CloseScreen).CallDeferred();
        };

        if (!steamPlatform) 
        {
            steamBtn.Disabled = true;
            steamBtn.TooltipText = LocTexts.ErrSteam; 
        }
        steamBtn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;

        var enetBtn = CreateButton(LocTexts.BtnEnet,
            new Color(0.0f, 0.65f, 0.85f), new Vector2(300, 60));
        enetBtn.Name = "BtnENet";
        enetBtn.Pressed += () =>
        {
            HostModeSettings.CurrentMode = HostMode.ENet;
            onModeSelectedAndContinue.Invoke();
            Callable.From(CloseScreen).CallDeferred();
        };
        enetBtn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;

        btnContainer.AddChild(steamBtn);
        btnContainer.AddChild(enetBtn);
            
        Vbox.AddChild(new Control { CustomMinimumSize = new Vector2(0, 10) });
            
        var settingsBtn = CreateButton(LocTexts.BtnProfile, new Color(0.3f, 0.3f, 0.35f), new Vector2(320, 45), 18);
        settingsBtn.Pressed += () => new ProfileSettingsScreen().OpenScreen(GetParent(), closeOthers: false);
        Vbox.AddChild(settingsBtn);

        _cancelBtn = CreateButton(LocTexts.BtnCancel, new Color(0.4f, 0.4f, 0.45f), new Vector2(140, 45), 20);
        _cancelBtn.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        _cancelBtn.Pressed += CloseScreen;
        Vbox.AddChild(_cancelBtn);
    }
}
