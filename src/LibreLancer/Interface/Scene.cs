// MIT License - Copyright (c) Callum McGing
// This file is subject to the terms and conditions defined in
// LICENSE, which is part of this source code package

using WattleScript.Interpreter;

namespace LibreLancer.Interface
{
    [UiLoadable]
    [WattleScriptUserData]
    public class Scene : Container
    {
        private static float TouchZoom(UiWidget w)
        {
            if (w is Scene) return 1;
            var id = w.ID?.ToLowerInvariant() ?? "";
            if (id.StartsWith("navbox") || id.StartsWith("actionbox") || id == "radiationalert" ||
                id.StartsWith("nnbox") || (id.StartsWith("nn_") && id != "nnobj"))
                return 1.35f; // menu atas
            if (id == "contactpanel") return 1;
            if (id == "opencontacts") return 1.8f;
            if (id == "weaponpanel") return 1.2f;
            if (id == "" && w is Panel && w.Anchor is AnchorKind.BottomLeft or AnchorKind.BottomRight)
                return w.Anchor == AnchorKind.BottomLeft ? 1.5f : 1.2f; // daftar kontak dan info kapal
            if (w.Anchor == AnchorKind.Center && w.Height > 100 && w.Height <= 380)
                return 1.15f; // jendela dialog
            return 1;
        }

        private bool contactsOpened;

        public override void OnLayout(UiContext context, Layout layout, double delta)
        {
            CheckStyle(context);
            ClientRectangle = layout.Fill();
            var self = new Layout(ClientRectangle);
            for (int i = 0; i < Children.Count; i++)
            {
                var child = Children[i];
                if (child.ID == "weaponpanel" && child is Container guns)
                {
                    var open = false;
                    foreach (var item in guns.Children)
                        open |= item.ID == "weapons_list" && item.Visible;
                    LibreLancer.TouchControls.GunsOpen = open;
                }
                if (child.ID == "comms")
                {
                    // gambar orang yang bicara: kanan, di bawah bar atas
                    child.Anchor = AnchorKind.TopRight;
                    child.X = 0;
                    child.Y = 0; // gambarnya sendiri sudah berjarak 43 dari atas
                }

                // daftar kontak terbuka sejak awal, tetap bisa ditutup pemain
                if (!contactsOpened && child.ID == "contactpanel")
                {
                    child.Visible = true;
                    foreach (var other in Children)
                        if (other.ID == "opencontacts")
                            other.Visible = false;
                    contactsOpened = true;
                }

                if (AssistOptions.ModernContacts)
                    ModernContactsSkin.Apply(child);
                child.Zoom = TouchZoom(child);
                if (child.Zoom == 1)
                {
                    child.OnLayout(context, self, delta);
                    continue;
                }
                // ukuran induk diperkecil supaya jangkar (pojok/tengah) tetap di tempatnya
                var r = ClientRectangle;
                var z = child.Zoom;
                using var zoom = context.PushZoom(z);
                child.OnLayout(context, new Layout(new(r.X / z, r.Y / z, r.Width / z, r.Height / z)), delta);
            }
        }
    }
}
