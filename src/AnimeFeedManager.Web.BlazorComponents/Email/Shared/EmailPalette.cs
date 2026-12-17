namespace AnimeFeedManager.Web.BlazorComponents.Email.Shared;

/// <summary>Crayon palette and type tokens written inline into emails.</summary>
public static class EmailPalette
{
    // crayon-dark theme (app.css), written inline.
    public static class Dark
    {
        public const string Page = "#1e1e22";
        public const string Card = "#2a2a30";
        public const string Strip = "#33333a";
        public const string Text = "#fbf7ec";
        public const string Muted = "#b0aba2";
        public const string Arrow = "#ff6b5a";
        public const string Red = "#ff6b5a";
        public const string Yellow = "#ffe066";
        public const string Button2 = "#3a3a42";
        public const string OnButton2 = "#fbf7ec";
        public const string Tip = "#1f3a52";
        public const string OnTip = "#d9ecff";
        public const string Hairline = "#40404a";
    }

    // crayon theme (app.css), applied by the prefers-color-scheme: light override.
    public static class Light
    {
        public const string Page = "#fff6dc";
        public const string Card = "#fffdf7";
        public const string Strip = "#ffe9b8";
        public const string Text = "#1b1b1b";
        public const string Muted = "#5c5c5c";
        public const string Arrow = "#e0402f";
        public const string Red = "#ff4f3d";
        public const string Yellow = "#ffd23f";
        public const string Button2 = "#ffe9b8";
        public const string OnButton2 = "#1b1b1b";
        public const string Tip = "#a7d8ff";
        public const string OnTip = "#1b1b1b";
        public const string Hairline = "#ead6a0";
    }

    // Text on red/yellow in both palettes.
    public const string OnAccent = "#1b1b1b";

    // Unquoted so Blazor's attribute encoding doesn't turn quotes into entities for email sanitizers.
    // Marker faces resolve per-OS; elsewhere headings fall through to sans-serif.
    public const string Marker = "Marker Felt, Segoe Print, Chalkboard SE, ui-rounded, system-ui, sans-serif";
    public const string Sans = "system-ui, -apple-system, Segoe UI, Roboto, Helvetica, Arial, sans-serif";
    public const string Radius = "12px";
    public const string RadiusTop = "12px 12px 0 0";
    public const string RadiusSm = "8px";
}
