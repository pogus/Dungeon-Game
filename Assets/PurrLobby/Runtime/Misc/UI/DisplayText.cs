using System.Text;
using TMPro;

namespace PurrLobby
{
    /// <summary>
    /// Steam names can hold decorative symbols (e.g. ༺Name༻) the menu fonts don't have. TMP would draw a box and log a
    /// "character was not found" warning, so drop every character the text's font (and its fallbacks) can't draw.
    /// </summary>
    public static class DisplayText
    {
        // Characters past U+FFFF (emoji) only have the int overload, which skips fallbacks.
        private static bool HasWide(TMP_FontAsset font, int code)
        {
            if (font.HasCharacter(code)) return true;
            if (font.fallbackFontAssetTable != null)
                foreach (var fallback in font.fallbackFontAssetTable)
                    if (fallback != null && fallback.HasCharacter(code)) return true;
            return false;
        }

        public static string Safe(TMP_Text target, string text)
        {
            if (string.IsNullOrEmpty(text) || target == null || target.font == null) return text;
            var font = target.font;
            StringBuilder sb = null;
            for (int i = 0; i < text.Length; i++)
            {
                int length = char.IsSurrogatePair(text, i) ? 2 : 1;
                uint code = length == 2 ? (uint)char.ConvertToUtf32(text, i) : text[i];
                bool keep = char.IsWhiteSpace(text[i]) || char.IsControl(text[i]) ||
                            (code <= 0xFFFF ? font.HasCharacter((char)code, true, true) : HasWide(font, (int)code));
                if (!keep && sb == null) sb = new StringBuilder(text, 0, i, text.Length);
                if (keep && sb != null) sb.Append(text, i, length);
                i += length - 1;
            }
            if (sb == null) return text;
            string result = sb.ToString().Trim();
            return result.Length > 0 ? result : "Player";
        }
    }
}
