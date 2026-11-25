using System.Numerics;

namespace ARBot.Common.Coordinates
{
    /// <summary>
    /// <b>Projekce kamery, jejiz obraz driver otaci o 180°</b> (leva D435, <c>Swap = true</c> v ARBotHW;
    /// parametr <c>swapproj=fixed</c>, tema registru <c>vid-leva-kamera-hlavni-bod</c>).
    ///
    /// <para>Driver obraci poradi pixelu hloubky i barvy, takze ulozeny pixel (u', v') je surovy pixel
    /// (W−1−u', H−1−v') a bod v ramci otoceneho obrazu je S·p se S = diag(−1, −1, 1). Montaz
    /// (<c>Profile.LeftCameraTransform</c>) se vztahuje k otocenemu ramci. Spravna projekce ulozeneho
    /// obrazu proto potrebuje:</para>
    /// <list type="bullet">
    /// <item>hlavni bod barvy i hloubky (W−1−PPx, H−1−PPy). Stred pixelu je v RealSense
    /// i v <see cref="CameraProjection"/> na celem cisle; vzorec W−PP v puvodnim driveru je o 1 px vedle
    /// (revize 13. 10. 2026, doc/traversability-grid.md);</item>
    /// <item>totez u inverzni intrinsiky, ze ktere vznika tabulka paprsku hloubky;</item>
    /// <item>extrinsiky barva–hloubka S·M·S (v konvenci radkoveho vektoru <see cref="Matrix4x4"/>);</item>
    /// <item>u zkresleni Brown–Conrady opacne znamenko tangencialnich koeficientu p1, p2 (Coeffs[2],
    /// Coeffs[3]); radialni cast je vuci otoceni symetricka. D435 hlasi koeficienty nulove (model None),
    /// takze tahle vetev na zarizeni nebezi, kryje ji jen test.</item>
    /// </list>
    /// Je to totez jako vratit pixel do suroveho obrazu, projit puvodni retez a bod vynasobit S.
    ///
    /// <para><b>Puvodni driver</b> (<c>swapproj=legacy</c>, vychozi) prevraci hlavni bod v intrinsice
    /// i v jeji inverzi, jenze <see cref="Intrinsics.Inverse"/> vraci pro model None tentyz objekt, takze
    /// se obe prevraceni zrusi; barevnou intrinsiku a extrinsiky neprevraci vubec. Prehrani 24. 11. 2026
    /// (<c>ARBot.Analyze rozkladkoridoru --snimky</c>, 12 jizd) namerilo, ze barva a hloubka leve kamery
    /// jsou dnes proti sobe posunute o 23–28 px, s touhle opravou o 3–6 px (prava kamera 0–4 px). Montaz
    /// v <c>Profile</c> je ale namerena proti puvodni projekci (u leve kamery vychazi s opravou sklon
    /// o +0,40° jinak, <c>ARBot.Analyze montaz</c> varianta B), proto je oprava za parametrem a zapnout
    /// ji patri spolu s premerenim montaze. Viz doc/traversability-grid.md.</para>
    /// </summary>
    public static class SwapProjection
    {
        private static readonly Matrix4x4 S = Matrix4x4.CreateScale(-1, -1, 1);

        /// <summary>
        /// Kopie intrinsiky pro obraz otoceny o 180°: hlavni bod (W−1−PPx, H−1−PPy), u modelu
        /// Brown–Conrady otocene znamenko p1, p2. Vstup se nemeni.
        /// </summary>
        /// <param name="raw">Intrinsika suroveho (neotoceneho) streamu, jak ji hlasi RealSense.</param>
        public static Intrinsics RotateIntrinsics(Intrinsics raw)
        {
            var c = raw.Coeffs != null ? (float[])raw.Coeffs.Clone() : new float[5];
            bool tangencialni = raw.Model == Intrinsics.Distortion.BrownConrady
                                || raw.Model == Intrinsics.Distortion.ModifiedBrownConrady
                                || raw.Model == Intrinsics.Distortion.InverseBrownConrady;
            if (tangencialni && c.Length >= 4)
            {
                c[2] = -c[2];
                c[3] = -c[3];
            }
            return new Intrinsics
            {
                Width = raw.Width,
                Height = raw.Height,
                Fx = raw.Fx,
                Fy = raw.Fy,
                Model = raw.Model,
                Coeffs = c,
                PPx = raw.Width - 1 - raw.PPx,
                PPy = raw.Height - 1 - raw.PPy,
            };
        }

        /// <summary>
        /// Extrinsika (transformace mezi dvema kamerami tehoz zarizeni) prevedena do ramce otoceneho
        /// obrazu: S·M·S se S = diag(−1, −1, 1). Posun v X a Y meni znamenko, rotace kolem opticke osy
        /// zustava, rotace kolem X a Y meni znamenko.
        /// </summary>
        /// <param name="raw">Extrinsika v surovem ramci (z <c>Extrinsic2Transform</c> v HAL).</param>
        public static Matrix4x4 RotateExtrinsics(Matrix4x4 raw) => S * raw * S;

        /// <summary>
        /// Barevna projekce (bez hloubky) otocene kamery - obdoba vetve <c>depthIntrin == null</c>
        /// v <c>D435Camera.CreateProjector</c>. Montaz se nastavuje az potom pres
        /// <see cref="CameraProjection.SetOrientation"/>.
        /// </summary>
        /// <param name="colorRaw">Surova intrinsika barevneho streamu.</param>
        /// <param name="colorToDepthRaw">Surova extrinsika barva → hloubka (jde do <c>from</c>).</param>
        /// <param name="depthToColorRaw">Surova extrinsika hloubka → barva (jde do <c>to</c>).</param>
        public static CameraProjection CreateColor(Intrinsics colorRaw, Matrix4x4 colorToDepthRaw,
                                                   Matrix4x4 depthToColorRaw)
        {
            // Dva samostatne objekty: v puvodnim kodu bylo jadro chyby prave to, ze Inverse() vratil
            // tentyz objekt a druha uprava zrusila prvni.
            var i = RotateIntrinsics(colorRaw);
            var ii = RotateIntrinsics(colorRaw).Inverse();
            return new CameraProjection(i, ii, RotateExtrinsics(colorToDepthRaw), RotateExtrinsics(depthToColorRaw));
        }

        /// <summary>
        /// Hloubkova projekce otocene kamery vcetne barevne intrinsiky a extrinsik barva–hloubka
        /// (<see cref="CameraProjection.SetColorAlignment"/>) - obdoba hloubkove vetve
        /// <c>D435Camera.CreateProjector</c>. Montaz se nastavuje az potom pres
        /// <see cref="CameraProjection.SetOrientation"/>.
        /// </summary>
        /// <param name="colorRaw">Surova intrinsika barevneho streamu.</param>
        /// <param name="depthRaw">Surova intrinsika hloubkoveho streamu.</param>
        /// <param name="colorToDepthRaw">Surova extrinsika barva → hloubka.</param>
        /// <param name="depthToColorRaw">Surova extrinsika hloubka → barva.</param>
        public static CameraProjection CreateDepth(Intrinsics colorRaw, Intrinsics depthRaw,
                                                   Matrix4x4 colorToDepthRaw, Matrix4x4 depthToColorRaw)
        {
            var d = RotateIntrinsics(depthRaw);
            var di = RotateIntrinsics(depthRaw).Inverse();
            var proj = new CameraProjection(d, di, Matrix4x4.Identity, Matrix4x4.Identity);
            proj.SetColorAlignment(RotateIntrinsics(colorRaw),
                                   RotateExtrinsics(colorToDepthRaw),
                                   RotateExtrinsics(depthToColorRaw));
            return proj;
        }
    }
}
