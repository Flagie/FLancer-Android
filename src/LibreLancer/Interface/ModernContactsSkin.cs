using System;
using System.Numerics;
using LibreLancer.Graphics;

namespace LibreLancer.Interface;

// Daftar kontak "Modern": kepala kaca biru tua, ke bawah memudar sampai tembus penuh
internal static class ModernContactsSkin
{
    private const float Width = 172, Tools = 28, Filters = 22, Row = 11;
    private const int Rows = 9;
    private static readonly Color4 Steel = new(0.72f, 0.83f, 0.87f, 1f);
    private static readonly Color4 Gold = new(1f, 0.84f, 0f, 1f);
    private static UiRenderable? box;

    public static void Apply(UiWidget w)
    {
        var id = w.ID?.ToLowerInvariant();
        if (id == "opencontacts")
        {
            var low = AssistOptions.ContactPosition == 1;
            w.Anchor = low ? AnchorKind.BottomLeft : AnchorKind.TopLeft;
            w.X = 4;
            w.Y = 4;
        }
        if (id != "contactpanel" || w is not Container panel) return;
        if (box == null)
        {
            box = new UiRenderable();
            box.AddElement(new Background());
        }
        // 0 = mentok pojok kiri atas (menutupi FPS), 1 = bawah
        var bottom = AssistOptions.ContactPosition == 1;
        w.Anchor = bottom ? AnchorKind.BottomLeft : AnchorKind.TopLeft;
        w.X = 0;
        w.Y = 0;
        w.Width = Width;
        w.Height = Tools + Filters + Rows * Row + 2;
        w.Background = box;
        Arrange(panel);
    }

    private static void Arrange(Container parent)
    {
        foreach (var child in parent.Children)
        {
            var id = child.ID?.ToLowerInvariant();
            if (child is Button button)
            {
                var (cell, row) = id switch
                {
                    "nextenemy" => (0, 0), "scanship" or "tractorselected" => (1, 0),
                    "showwireframe" => (2, 0), "showcontactlist" => (3, 0),
                    "filter_important" => (0, 1), "filter_ship" => (1, 1), "filter_station" => (2, 1),
                    "filter_loot" => (3, 1), "filter_all" => (4, 1),
                    _ => (-1, 0)
                };
                if (cell < 0) continue;
                var cw = Width / (row == 0 ? 4 : 5);
                button.X = cell * cw;
                button.Y = row == 0 ? 0 : Tools;
                button.Width = cw;
                button.Height = row == 0 ? Tools : Filters;
                button.Icon = id;
            }
            else if (child is ContactList list)
            {
                list.X = 2;
                list.Y = Tools + Filters + 1;
                list.Width = Width - 2;
                list.Height = Rows * Row;
                list.DisplayRowCount = Rows;
            }
            else if (child is Container c)
                Arrange(c);
        }
    }

    private class Background : DisplayElement
    {
        protected override void Render(UiContext context, DrawList2D drawList, RectangleF r, Color4 tint)
        {
            float head = Tools + Filters;
            var headGlass = new Color4(0.12f, 0.22f, 0.29f, 0.90f);
            var listGlass = new Color4(0.09f, 0.16f, 0.22f, 0.85f);
            var trim = new Color4(0.30f, 0.62f, 0.74f, 0.85f);
            var divider = new Color4(0.30f, 0.46f, 0.55f, 0.80f);
            var glow = new Color4(0.60f, 0.90f, 1f, 0.90f);

            RectangleF Area(float x, float y, float w, float h) =>
                context.PointsToPixels(new RectangleF(r.X + x, r.Y + y, w, h));
            void Fade(float x, float y, float w, float h, Color4 top, Color4 bottom) =>
                drawList.DrawVerticalGradient(Area(x, y, w, h), top, bottom);
            void Line(float x, float y, float w, float h, Color4 color) =>
                drawList.FillRectangle(Area(x, y, w, h), color);
            // siku sudut: dx/dy menunjuk ke arah dalam
            void Corner(float x, float y, float dx, float dy, float len)
            {
                Line(dx > 0 ? x : x - len, dy > 0 ? y : y - 0.9f, len, 0.9f, trim);
                Line(dx > 0 ? x : x - 0.9f, dy > 0 ? y : y - len, 0.9f, len, trim);
            }

            // kaca: kepala pekat, baris 1-5 gelap, lalu memudar sampai tembus
            Fade(0, 0, r.Width, head, headGlass, headGlass with { A = 0.86f });
            Fade(0, head, r.Width, Row * 5, listGlass, listGlass with { A = 0.70f });
            Fade(0, head + Row * 5, r.Width, Row * 2.5f, listGlass with { A = 0.70f }, listGlass with { A = 0.32f });
            Fade(0, head + Row * 7.5f, r.Width, Row * 1.5f, listGlass with { A = 0.32f }, listGlass with { A = 0f });

            // pemisah ikon
            for (int i = 1; i < 4; i++) Line(i * r.Width / 4, 1, 0.8f, Tools - 2, divider);
            for (int i = 1; i < 5; i++) Line(i * r.Width / 5, Tools + 1.5f, 0.8f, Filters - 2, divider);
            Line(0, head, r.Width, 0.8f, divider);
            // garis pemisah bercahaya di bawah baris aksi
            Fade(0, Tools - 3, r.Width, 3, glow with { A = 0f }, glow with { A = 0.30f });
            Line(0, Tools, r.Width, 1, glow);
            Fade(0, Tools + 1, r.Width, 3, glow with { A = 0.25f }, glow with { A = 0f });

            // bingkai samping memudar ke bawah
            Line(0, 0, r.Width, 0.9f, trim);
            foreach (var x in new[] { 0f, r.Width - 0.9f })
            {
                Line(x, 0, 0.9f, head, trim);
                Fade(x, head, 0.9f, Row * 8, trim, trim with { A = 0f });
            }
            // siku luar dan dalam seperti rancangan
            Corner(0, 0, 1, 1, 10);
            Corner(r.Width, 0, -1, 1, 10);
            Corner(2.5f, 2.5f, 1, 1, 4);
            Corner(r.Width - 2.5f, 2.5f, -1, 1, 4);
            Corner(2.5f, Tools - 3, 1, -1, 4);
            Corner(r.Width - 2.5f, Tools - 3, -1, -1, 4);
        }
    }

    // ikon buatan sendiri (bukan aset game), koordinat dalam kotak 0..1
    public static void DrawIcon(UiContext context, DrawList2D drawList, string id, RectangleF area, bool active)
    {
        var r = context.PointsToPixels(area);
        float size = MathF.Min(r.Width, r.Height) * 0.72f;
        float ox = r.X + (r.Width - size) / 2, oy = r.Y + (r.Height - size) / 2;
        var color = active || id == "showcontactlist" ? Gold : Steel;

        Vector2 P(float x, float y) => new(ox + x * size, oy + y * size);
        void Box(float x, float y, float w, float h) =>
            drawList.FillRectangle(new RectangleF(ox + x * size, oy + y * size, w * size, h * size), color);
        void Line(float x1, float y1, float x2, float y2) =>
            drawList.DrawLine(color, P(x1, y1), P(x2, y2), MathF.Max(2, size * 0.08f));
        // pesawat: dua segitiga yang diisi baris demi baris
        void Ship(float cx, float top, float h)
        {
            const int steps = 32;
            for (int i = 0; i < steps; i++)
            {
                float t = (i + 0.5f) / steps, half = t * h * 0.42f;
                float y = top + i * h / steps, step = h / steps + 0.01f;
                if (t < 0.75f) Box(cx - half, y, half * 2, step);
                else
                {
                    float gap = (t - 0.75f) * h * 0.9f;
                    Box(cx - half, y, half - gap, step);
                    Box(cx + gap, y, half - gap, step);
                }
            }
        }
        void Ring(float cx, float cy, float rad)
        {
            for (int i = 0; i < 16; i++)
            {
                float a = i * MathF.PI / 8, b = (i + 1) * MathF.PI / 8;
                Line(cx + MathF.Cos(a) * rad, cy + MathF.Sin(a) * rad, cx + MathF.Cos(b) * rad, cy + MathF.Sin(b) * rad);
            }
        }

        switch (id)
        {
            case "nextenemy":
                Box(0f, 0.44f, 0.22f, 0.16f);
                Line(0.16f, 0.3f, 0.38f, 0.52f);
                Line(0.38f, 0.52f, 0.16f, 0.74f);
                Ship(0.72f, 0.1f, 0.82f);
                break;
            case "scanship":
            case "tractorselected":
                Box(0.14f, 0.08f, 0.72f, 0.12f);
                Ship(0.5f, 0.14f, 0.8f);
                break;
            case "showwireframe":
                foreach (var (x, y, dx, dy) in new[]
                         { (0.08f, 0.08f, 1f, 1f), (0.92f, 0.08f, -1f, 1f), (0.08f, 0.92f, 1f, -1f), (0.92f, 0.92f, -1f, -1f) })
                {
                    Line(x, y, x + dx * 0.2f, y);
                    Line(x, y, x, y + dy * 0.2f);
                }
                Ship(0.5f, 0.2f, 0.6f);
                break;
            case "showcontactlist":
                Line(0.14f, 0.1f, 0.14f, 0.9f);
                Line(0.04f, 0.24f, 0.14f, 0.1f);
                Line(0.24f, 0.24f, 0.14f, 0.1f);
                Line(0.04f, 0.76f, 0.14f, 0.9f);
                Line(0.24f, 0.76f, 0.14f, 0.9f);
                for (int i = 0; i < 4; i++) Box(0.36f, 0.14f + i * 0.21f, i % 2 == 0 ? 0.62f : 0.46f, 0.1f);
                break;
            case "filter_important":
                Box(0.43f, 0.08f, 0.14f, 0.6f);
                Box(0.43f, 0.78f, 0.14f, 0.14f);
                break;
            case "filter_ship":
                Ship(0.5f, 0.1f, 0.82f);
                break;
            case "filter_station":
                Box(0.06f, 0.44f, 0.88f, 0.12f);
                Box(0.44f, 0.12f, 0.12f, 0.76f);
                Box(0.18f, 0.26f, 0.12f, 0.48f);
                Box(0.70f, 0.26f, 0.12f, 0.48f);
                break;
            case "filter_loot":
                Line(0.5f, 0.06f, 0.9f, 0.28f);
                Line(0.9f, 0.28f, 0.9f, 0.72f);
                Line(0.9f, 0.72f, 0.5f, 0.94f);
                Line(0.5f, 0.94f, 0.1f, 0.72f);
                Line(0.1f, 0.72f, 0.1f, 0.28f);
                Line(0.1f, 0.28f, 0.5f, 0.06f);
                Line(0.1f, 0.28f, 0.5f, 0.5f);
                Line(0.9f, 0.28f, 0.5f, 0.5f);
                Line(0.5f, 0.5f, 0.5f, 0.94f);
                break;
            default:
                Ring(0.5f, 0.32f, 0.24f);
                Ring(0.33f, 0.64f, 0.24f);
                Ring(0.67f, 0.64f, 0.24f);
                break;
        }
    }
}
