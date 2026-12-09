using System.Text;

namespace LethalCurse;

/// <summary>
/// La police du HUD de Lethal Company n'a pas les lettres accentuées :
/// on les remplace par leur version sans accent avant affichage.
/// </summary>
internal static class HudText
{
    private const string From = "àâäáãåçéèêëíìîïñóòôöõúùûüýÿÀÂÄÁÃÅÇÉÈÊËÍÌÎÏÑÓÒÔÖÕÚÙÛÜÝœŒæÆ’«»";
    private const string To   = "aaaaaaceeeeiiiinooooouuuuyyAAAAAACEEEEIIIINOOOOOUUUUY\0\0\0\0'\"\"";

    public static string Sanitize(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            switch (c)
            {
                case 'œ': sb.Append("oe"); continue;
                case 'Œ': sb.Append("OE"); continue;
                case 'æ': sb.Append("ae"); continue;
                case 'Æ': sb.Append("AE"); continue;
            }
            var i = From.IndexOf(c);
            sb.Append(i >= 0 ? To[i] : c);
        }
        return sb.ToString();
    }
}
