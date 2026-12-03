using UnityEditor;
using UnityEngine;

/// <summary>Настройки импорта спрайтов темы (Resources/MURAS/UI): спрайт, 9-slice рамки, 200 px на единицу (рисованы в 2x),
/// без мип-карт и сжатия — чтобы градиенты и тонкий орнамент не размывались.</summary>
public class MurasThemeImporter : AssetPostprocessor
{
    const string Dir = "Assets/Game/Resources/MURAS/UI/";

    static Vector4 Border(string name)
    {
        switch (name)
        {
            case "panel": return new Vector4(64, 64, 64, 64);
            case "shadow": return new Vector4(96, 96, 96, 96);
            case "band": return new Vector4(56, 0, 56, 0);
            case "button":
            case "button_rim": return new Vector4(32, 32, 32, 32);
            case "card": return new Vector4(28, 28, 28, 28);
            case "plate": return new Vector4(40, 40, 40, 40);
            case "book_cover": return new Vector4(64, 64, 64, 64);
            case "book_page": return new Vector4(48, 48, 48, 48);
            case "bookmark": return new Vector4(20, 0, 56, 0);
            case "slot":
            case "slot_ring": return new Vector4(40, 40, 40, 40);
            default: return Vector4.zero;
        }
    }

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Dir)) return;
        var ti = (TextureImporter)assetImporter;
        string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.spritePixelsPerUnit = 200f;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.filterMode = FilterMode.Bilinear;
        ti.wrapMode = name == "felt" || name == "band" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        var s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        s.spriteMeshType = SpriteMeshType.FullRect;      // для Sliced/Tiled
        s.spriteBorder = Border(name);
        s.spriteAlignment = (int)SpriteAlignment.Center;
        ti.SetTextureSettings(s);
    }
}
