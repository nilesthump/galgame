using Godot;
using AfterHours.Core;

namespace AfterHours;

public partial class Main
{
    private static void ConfigureFontFallback(Font font, LanguageInfo language)
    {
        // Android can select a Latin font for isolated CJK punctuation. Resolve
        // the appropriate CJK font once and include punctuation in the same fallback.
        string title = language.Name;
        string suffix = language.Code.StartsWith("ja") ? " JP" : " SC";
        var paths = OS.GetSystemFontPathForText("sans-serif", title, language.Code, "Hani");
        foreach (var path in paths)
        {
            var file = new FontFile();
            if (file.LoadDynamicFont(path) != Error.Ok || !file.HasChar(title[0]) || !file.HasChar(0x3002)) continue;
            Font cjk = file;
            for (int i = 0; i < file.GetFaceCount(); ++i)
            {
                var face = new FontVariation { BaseFont = file, VariationFaceIndex = i };
                if (face.GetFontName().EndsWith(suffix)) { cjk = face; break; }
            }
            font.Fallbacks = new Godot.Collections.Array<Font> { cjk };
            break;
        }
    }

    // Content coordinates stay at 1600 x 900 even for third-party cartridges.
    // Backgrounds use the whole viewport. The interactive canvas fits the safe area.
    private Rect2 _mobileBounds = new(0, 0, Width, Height);

    private void UpdateMobileLayout()
    {
        if (!IsMobileLayout) return;
        var view = GetViewportRect().Size;
        Vector2 pixels = DisplayServer.WindowGetSize();
        if (view.X <= 0 || view.Y <= 0) return;
        var safe = new Rect2(Vector2.Zero, view);
        if (OS.HasFeature("android") && pixels.X > 0 && pixels.Y > 0)
        {
            Rect2 area = DisplayServer.GetDisplaySafeArea();
            var inset = safe.Intersection(new Rect2(area.Position * view / pixels, area.Size * view / pixels));
            if (inset.HasArea()) safe = inset;
        }

        SetAnchorsPreset(LayoutPreset.TopLeft);
        Size = new(Width, Height);
        Scale = Vector2.One * Mathf.Min(safe.Size.X / Width, safe.Size.Y / Height);
        Position = safe.GetCenter() - Size * Scale * .5f;
        _mobileBounds = new Rect2(-Position / Scale, view / Scale);
        _cabinet?.QueueRedraw();
        if (_surface == null) return;
        foreach (var child in _surface.GetChildren())
            if (child is Control layer && layer.HasMeta("bleed")) CoverMobileBackground(layer);
    }

    // A full composition (title or CG) must retain its original framing. Extend
    // its outermost colours into the device margins, fading them to dark blue.
    private Shader _artEdges;

    private void CoverMobileBackground(Control layer)
    {
        layer.SetMeta("bleed", true);
        layer.Position = _mobileBounds.Position;
        layer.Size = _mobileBounds.Size;
        if (layer.Name != "FramedArt" || layer is not TextureRect art) return;
        art.StretchMode = TextureRect.StretchModeEnum.Scale;
        if (art.Material == null)
        {
            _artEdges ??= new Shader { Code = """
                shader_type canvas_item;
                uniform vec2 origin;
                uniform vec2 extent;
                void fragment() {
                    vec2 uv = (UV - origin) / extent;
                    vec2 edge = clamp(uv, vec2(0.0), vec2(1.0));
                    float dist = length(uv - edge);
                    vec4 sample_color = texture(TEXTURE, edge);
                    COLOR = mix(sample_color, vec4(0.022, 0.061, 0.115, 1.0), smoothstep(0.0, 0.075, dist));
                }
                """ };
            art.Material = new ShaderMaterial { Shader = _artEdges };
        }
        var material = (ShaderMaterial)art.Material;
        material.SetShaderParameter("origin", -layer.Position / layer.Size);
        material.SetShaderParameter("extent", Size / layer.Size);
    }
}
