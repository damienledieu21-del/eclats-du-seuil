using System;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.26.1 (relecture indépendante de la PR #439 : le panneau des réglages de la pause recouvrait l'indication « F : … ») : ses rangées, sans
    /// Unity, dans le cadre du centre (900 × 1 080, origine en haut à gauche, milieu de l'écran). Au PC, tout le panneau tient entre la
    /// boussole et la plus haute indication (deux lignes) ; au téléphone, où il est agrandi, l'indication se tait pendant la pause.
    /// </summary>
    public static class PausePanelLayout
    {
        public const float Width = 560f, Height = 496f, CenterX = 450f, CenterY = 541f, RowHeight = 42f;

        /// <summary>Milieu de chaque rangée, depuis le haut du panneau.</summary>
        public const float Title = 28f, Mouse = 72f, Invert = 118f, Sensitivity = 164f, Quality = 210f, Brightness = 256f, Volume = 302f, VolumeHint = 334f,
            Interface = 367f, Creator = 413f, Quit = 459f;

        /// <summary>Hauteur du titre et de l'aide du volume.</summary>
        public const float TitleHeight = 36f, HintHeight = 18f;

        /// <summary>Les rangées de haut en bas : milieu et hauteur.</summary>
        public static readonly (float Center, float Height)[] Rows =
        {
            (Title, TitleHeight), (Mouse, RowHeight), (Invert, RowHeight), (Sensitivity, RowHeight), (Quality, RowHeight), (Brightness, RowHeight),
            (Volume, RowHeight), (VolumeHint, HintHeight), (Interface, RowHeight), (Creator, RowHeight), (Quit, RowHeight),
        };

        /// <summary>Le panneau sur le canevas de largeur <paramref name="canvasWidth"/>, agrandi de <paramref name="scale"/> autour de son milieu.</summary>
        public static UiBox Box(float canvasWidth, float scale = 1f) =>
            new UiBox(canvasWidth / 2f - 450f + CenterX - Width * scale / 2f, CenterY - Height * scale / 2f, Width * scale, Height * scale);
    }
}
