// MIT License - Copyright (c) Callum McGing
// This file is subject to the terms and conditions defined in
// LICENSE, which is part of this source code package

using System;
using System.Numerics;
using LibreLancer.Graphics;
using WattleScript.Interpreter;

namespace LibreLancer.Interface
{
    [UiLoadable]
    [WattleScriptUserData]
    public class DisplayImage : DisplayElement
    {
        public InterfaceImage? Image { get; set; }
        public InterfaceColor? Tint { get; set; }

        public float Angle { get; set; }
        public float ScaleX { get; set; } = 1;
        public float ScaleY { get; set; } = 1;
        public float OffsetX { get; set; }
        public float OffsetY { get; set; }

        public bool OneInvSrcColor { get; set; } = false;

        private Texture2D? texture;

        public DisplayImage()
        {
        }

        public DisplayImage(InterfaceImage? image, InterfaceColor? tint = null)
        {
            Image = image;
            Tint = tint;
        }

        protected override void Render(UiContext context, DrawList2D drawList, RectangleF clientRectangle, Color4 tint)
        {
            if (!Enabled || Image == null) return;
            // sudut bingkai pilih: tekstur aslinya kecil dan pecah di layar HP, jadi digambar garis
            if (Image.Name?.StartsWith("tgtcorner_", StringComparison.Ordinal) == true)
            {
                var corner = (Tint ?? InterfaceColor.White).GetColor(context.GlobalTime) * tint;
                DrawCorner(drawList, context.PointsToPixels(clientRectangle), Image.Name, corner);
                return;
            }
            // penanda waypoint: sama, teksturnya kecil dan buram saat diperbesar
            if (Image.Name == "waypoint_onscreen")
            {
                var purple = Tint?.GetColor(context.GlobalTime) ?? new Color4(1f, 0.15f, 1f, 1f);
                DrawWaypoint(drawList, context.PointsToPixels(clientRectangle), purple * tint);
                return;
            }
            if (!CanRender(context)) return;
            var color = (Tint ?? InterfaceColor.White).GetColor(context.GlobalTime) * tint;
            var blendMode = OneInvSrcColor ? BlendMode.OneInvSrcColor : BlendMode.Normal;
            clientRectangle.Width *= ScaleX;
            clientRectangle.Height *= ScaleY;
            var rect = context.PointsToPixels(clientRectangle);

            if (Image.Type == InterfaceImageKind.Triangle)
            {
                var x = rect.X;
                var y = rect.Y;
                var w = rect.Width;
                var h = rect.Height;
                var dc = Image.DisplayCoords;
                var pa = new Vector2(x + dc.X0 * w, y + dc.Y0 * h);
                var pb = new Vector2(x + dc.X1 * w, y + dc.Y1 * h);
                var pc = new Vector2(x + dc.X2 * w, y + dc.Y2 * h);
                drawList.DrawTriangle(texture!, pa, pb, pc,
                    new Vector2(Image.TexCoords.X0, 1 - Image.TexCoords.Y0),
                    new Vector2(Image.TexCoords.X1, 1 - Image.TexCoords.Y1),
                    new Vector2(Image.TexCoords.X2, 1 - Image.TexCoords.Y2),
                    color
                );
            }
            else
            {
                var animX = (float)(context.GlobalTime * (Image.AnimU * (Image.TexCoords.X3 - Image.TexCoords.X0)));
                var animY = (float)(context.GlobalTime * (Image.AnimV * (Image.TexCoords.Y3 - Image.TexCoords.Y0)));
                var anim = new Vector2(animX, animY);
                var src = new TexSource(
                    new Vector2(Image.TexCoords.X0, Image.TexCoords.Y0) + anim,
                    new Vector2(Image.TexCoords.X0 + Image.TexCoords.X3, Image.TexCoords.Y0) + anim,
                    new Vector2(Image.TexCoords.X0, Image.TexCoords.Y0 + Image.TexCoords.Y3) + anim,
                    new Vector2(Image.TexCoords.X0 + Image.TexCoords.X3, Image.TexCoords.Y0 + Image.TexCoords.Y3) + anim
                );
                var a = Angle + Image.Angle;
                if (Math.Abs(a) > float.Epsilon)
                {
                    var oX = context.PointsToPixels(OffsetX);
                    var oY = context.PointsToPixels(OffsetY);
                    var cos = MathF.Cos(Angle);
                    var sin = MathF.Sin(Angle);
                    var px = oX * cos - oY * sin;
                    var py = oX * sin + oY * cos;
                    rect.X += (int)px;
                    rect.Y += (int)py;
                    drawList.DrawRotated(
                        texture!, src, rect, new Vector2(Image.OriginX * rect.Width, Image.OriginY * rect.Height), color, blendMode,
                        a, Image.Flip, Image.Rotation);
                }
                else
                {
                    rect.X += context.PointsToPixels(OffsetX);
                    clientRectangle.Y += context.PointsToPixels(OffsetY);
                    drawList.Draw(texture!, src, rect, color, blendMode, Image.Flip, Image.Rotation);
                }
            }
        }

        private static void DrawCorner(DrawList2D drawList, Rectangle r, string name, Color4 color)
        {
            bool right = name.EndsWith("_tr") || name.EndsWith("_br");
            bool bottom = name.EndsWith("_bl") || name.EndsWith("_br");
            float size = MathF.Min(r.Width, r.Height);
            float thick = MathF.Max(2f, size * 0.09f);
            float inset = size * 0.08f + thick / 2;
            float radius = size * 0.3f;
            float length = size * 0.85f;

            // dihitung untuk sudut kiri atas, sudut lain dicerminkan
            Vector2 P(float x, float y) => new(
                right ? r.X + r.Width - x : r.X + x,
                bottom ? r.Y + r.Height - y : r.Y + y);

            Span<Vector2> path = stackalloc Vector2[10];
            path[0] = P(inset, length);
            for (int i = 0; i <= 7; i++)
            {
                float a = MathF.PI + i * (MathF.PI / 2) / 7;
                path[i + 1] = P(inset + radius + MathF.Cos(a) * radius, inset + radius + MathF.Sin(a) * radius);
            }
            path[9] = P(length, inset);

            var shadow = new Color4(0, 0, 0, color.A * 0.55f);
            drawList.DrawPolyline(path, (VertexDiffuse)shadow, thick + 2f);
            drawList.DrawPolyline(path, (VertexDiffuse)color, thick);
        }

        private static void DrawWaypoint(DrawList2D drawList, Rectangle r, Color4 color)
        {
            float size = MathF.Min(r.Width, r.Height);
            float half = size * 0.41f;
            float thick = MathF.Max(2f, size * 0.022f);
            var c = new Vector2(r.X + r.Width / 2f, r.Y + r.Height / 2f);

            Span<Vector2> path = stackalloc Vector2[5];
            path[0] = c + new Vector2(0, -half);
            path[1] = c + new Vector2(half, 0);
            path[2] = c + new Vector2(0, half);
            path[3] = c + new Vector2(-half, 0);
            path[4] = path[0];

            var shadow = new Color4(0, 0, 0, color.A * 0.55f);
            drawList.DrawPolyline(path, (VertexDiffuse)shadow, thick + 2f);
            drawList.DrawPolyline(path, (VertexDiffuse)color, thick);
        }

        private bool CanRender(UiContext context)
        {
            if (texture != null)
            {
                if (texture.IsDisposed)
                {
                    texture = context.Data.ResourceManager.FindTexture(Image?.TexName) as Texture2D;
                }

                return texture != null;
            }

            texture = context.Data.ResourceManager.FindTexture(Image?.TexName) as Texture2D;
            return texture != null;
        }
    }
}
