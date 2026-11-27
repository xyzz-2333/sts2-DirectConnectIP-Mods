#nullable enable
using System;
using System.Reflection;
using DirectConnectIP.Localization;
using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Nodes.Screens.PauseMenu;

namespace DirectConnectIP.QuickSl;

public static class QuickSlUi
{
    private const string QuickSlButtonName = "QuickSlBtn";
    private const string AbandonButtonName = "AbandonBtn";
    private const int DuplicateFlags = 14;

    public static void AddQuickSlButtons(NPauseMenu menu)
    {
        if (!QuickSlCore.CanRequestQuickSl() || !GodotObject.IsInstanceValid(menu)) return;

        var container = FindButtonContainer(menu);
        if (container == null || !GodotObject.IsInstanceValid(container)) return;

        if (GetField(menu, "_resumeButton") is not NPauseMenuButton resumeButton || !GodotObject.IsInstanceValid(resumeButton)) return;

        var template = GetField(menu, "_giveUpButton") as NPauseMenuButton;
        if (template == null || !GodotObject.IsInstanceValid(template))
        {
            template = resumeButton;
        }

        AddClonedButton(container, resumeButton, QuickSlButtonName, LocTexts.QuickSlBtnRestart, OnQuickSlClicked);
        AddClonedButton(container, template, AbandonButtonName, LocTexts.QuickSlBtnAbandon, () =>
        {
            ShowConfirm(LocTexts.QuickSlConfirmTitle, LocTexts.QuickSlConfirmText, OnAbandonClicked);
        });
    }

    private static void OnQuickSlClicked()
    {
        if (QuickSlCore.IsSinglePlayerRun) QuickSlCore.RequestSingleQuickSl();
        else QuickSlCore.RequestQuickSl();
    }

    private static void OnAbandonClicked()
    {
        if (QuickSlCore.IsSinglePlayerRun) QuickSlCore.RequestSingleAbandonRestart();
        else QuickSlCore.RequestAbandonRestart();
    }

    private static void AddClonedButton(Control parent, NPauseMenuButton template, string nodeName, string label, Action onClick)
    {
        if (parent.HasNode(nodeName)) return;

        if (template.Duplicate(DuplicateFlags) is not Control button) return;

        button.Name = nodeName;
        if (button.GetNodeOrNull("Label") is MegaLabel megaLabel)
        {
            megaLabel.SetTextAutoSize(label);
        }
        if (button.GetNodeOrNull("IconHolder") is Control iconHolder)
        {
            iconHolder.Visible = false;
        }

        parent.AddChild(button);

        ulong lastFireMs = 0;
        void Wrapped()
        {
            var now = Time.GetTicksMsec();
            if (now - lastFireMs < 500) return;
            lastFireMs = now;
            onClick();
        }

        button.GuiInput += ev =>
        {
            if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
            {
                Wrapped();
            }
        };
    }

    private static Control? FindButtonContainer(NPauseMenu menu)
    {
        try
        {
            if (menu.GetNode("%ButtonContainer") is Control container)
            {
                return container;
            }
        }
        catch
        {
            // 节点路径在不同版本可能变化，回退到字段反射
        }
        return GetField(menu, "_buttonContainer") as Control;
    }

    private static void ShowConfirm(string title, string text, Action onConfirm)
    {
        var dialog = new ConfirmationDialog
        {
            Title = title,
            DialogText = text,
            OkButtonText = LocTexts.BtnConfirm,
            CancelButtonText = LocTexts.BtnCancel
        };
        dialog.Confirmed += () =>
        {
            onConfirm();
            dialog.QueueFree();
        };
        dialog.Canceled += () => dialog.QueueFree();
        dialog.CloseRequested += () => dialog.QueueFree();

        var tree = (SceneTree)Engine.GetMainLoop();
        tree.Root.AddChild(dialog);
        dialog.PopupCentered();
    }

    private static object? GetField(object instance, string fieldName)
    {
        try
        {
            return instance.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(instance);
        }
        catch
        {
            return null;
        }
    }
}
