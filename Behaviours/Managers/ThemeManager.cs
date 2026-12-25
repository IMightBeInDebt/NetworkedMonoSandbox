#nullable enable
using UnityEngine;

namespace MonoSandbox.Behaviours.Managers;

public static class ThemeManager
{
    private static readonly Color[] Accents =
    {
        new Color32(71, 121, 196, 255), new Color32(190, 100, 100, 255), new Color32(145, 100, 190, 255), new Color32(104, 145, 106, 255),
    };

    private static readonly Color[] Cursors =
    {
        new Color(0.392f, 0.722f, 0.820f, 0.4509804f), new Color(0.745f, 0.392f, 0.392f, 0.4509804f),
        new Color(0.569f, 0.392f, 0.745f, 0.4509804f), new Color(0.41f, 0.57f, 0.42f, 0.4509804f),
    };

    public static readonly Color ButtonOff = new Color32(215, 225, 239, 255);
    public static readonly Color CursorBlocked = new Color(0.8314f, 0.2471f, 0.1569f, 0.4509804f);

    public static int Current;

    public static Color CursorColor => Cursors[Current];

    public static Color Accent(int theme) => Accents[Mathf.Clamp(theme, 0, Accents.Length - 1)];
}
