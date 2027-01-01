using System;
using System.Collections.Generic;

internal sealed class EraRelaunchLayout
{
    internal readonly List<EraArtPart> Art = new List<EraArtPart>();
    internal EraRect Logo, Note;
    internal float NotePixels;
    internal const float Tilt = 7f;

    internal static EraRelaunchLayout Plan(float width, float height)
    {
        var layout = new EraRelaunchLayout();
        layout.Art.Add(new EraArtPart("Doors", EraArt.Doors.Covering(1024, 1024, width / height), new EraRect(0, 0, width, height), 0));
        // In the doors' texture pixels, whose middle is 513, 287.
        const float signLeft = 322, signTop = 113, signWidth = 386, signHeight = 368;
        float size = Math.Max(width / 1020f, height / 574f);
        var sign = new EraRect(width / 2 + (signLeft - 513) * size, height / 2 - (signTop + signHeight - 287) * size, signWidth * size, signHeight * size);
        layout.Art.Add(new EraArtPart("Sign", EraArt.Sign, sign, 1));
        // On the board: its middle is 191, 218 in the sign's own pixels, from the top left.
        EraRect On(float x, float y, float w, float h) => new EraRect(sign.X + (191 + x - w / 2) * size, sign.Top - (218 + y + h / 2) * size, w * size, h * size);
        layout.Logo = On(0, -14, 262, 136);
        layout.Note = On(0, 82, 262, 18);
        layout.NotePixels = 18 * size;
        return layout;
    }
}
