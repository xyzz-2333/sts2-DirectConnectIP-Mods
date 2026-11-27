using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;

namespace DirectConnectIP.Helpers;

public static class ModUiHelper
{
    private const string SubmenuButtonPrefabPath = "res://scenes/ui/submenu_button.tscn";

    private static PackedScene _cachedButtonScene;
    private static readonly Dictionary<string, Texture2D> TextureCache = new();

    private static PackedScene GetButtonScene()
    {
        _cachedButtonScene ??= GD.Load<PackedScene>(SubmenuButtonPrefabPath);
        return _cachedButtonScene;
    }

    private static Texture2D GetOrLoadTexture(string customIconFileName)
    {
        if (string.IsNullOrEmpty(customIconFileName)) return null;

        if (TextureCache.TryGetValue(customIconFileName, out var cachedTex))
            return cachedTex;

        Texture2D loadedTexture = null;
        var resPath = customIconFileName.StartsWith("res://") ? customIconFileName : "res://" + customIconFileName;

        try
        {
            if (ResourceLoader.Exists(resPath))
            {
                loadedTexture = GD.Load<Texture2D>(resPath);
            }
            else if (FileAccess.FileExists(resPath))
            {
                var buffer = FileAccess.GetFileAsBytes(resPath);
                var img = new Image();
                if (img.LoadPngFromBuffer(buffer) == Error.Ok)
                {
                    loadedTexture = ImageTexture.CreateFromImage(img);
                }
            }
        }
        catch (Exception ex) 
        { 
            GD.PrintErr($"[DirectConnectIP] 图标加载异常: {ex.Message}"); 
        }

        if (loadedTexture != null)
        {
            TextureCache[customIconFileName] = loadedTexture;
        }

        return loadedTexture;
    }

    public static NSubmenuButton CreateCustomSubmenuButton(
        string newName,
        string locKeyPrefix,
        Color bgColor,
        Action<NButton> onClickAction,
        string customIconFileName = null
    ) 
    {
        var newBtn = GetButtonScene().Instantiate<NSubmenuButton>();
        newBtn.Name = newName;
        
        newBtn.CustomMinimumSize = new Vector2(330, 705);

        if (onClickAction != null)
        {
            newBtn.Connect(NClickableControl.SignalName.Released, Callable.From(onClickAction));
        }

        newBtn.Connect(Node.SignalName.Ready, Callable.From(() =>
        {
            newBtn.SetLocalization(locKeyPrefix);
            CustomizeAppearance(newBtn, bgColor, customIconFileName);
        }));

        return newBtn;
    }

    private static void CustomizeAppearance(NSubmenuButton btn, Color bgColor, string customIconFileName)
    {
        if (btn.FindChild("BgPanel", true, false) is Control { Material: ShaderMaterial oldMaterial } bgPanel)
        {
            bgPanel.Material = (ShaderMaterial)oldMaterial.Duplicate();
            bgPanel.SelfModulate = bgColor;
        }

        if (btn.FindChild("SubmenuPortrait", true, false) is not TextureRect iconRect ||
            string.IsNullOrEmpty(customIconFileName)) return;
        
        var tex = GetOrLoadTexture(customIconFileName);
        if (tex != null)
        {
            iconRect.Texture = tex;
        }
    }
}
