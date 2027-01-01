using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

internal readonly struct EraRect
{
    internal readonly float X, Y, Width, Height;
    internal EraRect(float x, float y, float width, float height) { X = x; Y = y; Width = width; Height = height; }
    internal float Right => X + Width;
    internal float Top => Y + Height;
    internal float CenterX => X + Width / 2;
    internal float CenterY => Y + Height / 2;
}

internal sealed class EraYearChapter
{
    internal readonly int Index;
    internal readonly string Title, Calendar;
    internal readonly IReadOnlyList<HistoryEntry> Entries;

    internal EraYearChapter(int index, IReadOnlyList<HistoryEntry> entries)
    {
        Index = index;
        Entries = entries;
        Title = entries[0].YearName;
        Calendar = entries[0].Year.ToString(CultureInfo.InvariantCulture);
    }

    internal string ZodiacKey => Title.Substring(Title.LastIndexOf(' ') + 1).ToLowerInvariant();
    internal string BannerText => (Title + " · " + Calendar).ToUpperInvariant();
}

internal static class EraYearWheel
{
    internal const int Slots = 12;
    internal const float DegreesPerStop = 360f / Slots;
    internal const int VisibleEachSide = 2;

    internal static List<EraYearChapter> BuildChapters(IReadOnlyList<HistoryEntry> entries) =>
        entries.GroupBy(entry => entry.YearName).Select((year, index) => new EraYearChapter(index, year.ToList())).ToList();

    internal static float AngleOf(int stop) => stop * DegreesPerStop;

    internal static int[] Face(bool late, int stops)
    {
        var face = Enumerable.Repeat(-1, Slots).ToArray();
        int half = Slots / 2, first = late ? half - VisibleEachSide : 0, last = late ? stops - 1 : Math.Min(stops - 1, half + VisibleEachSide);
        for (int stop = first; stop <= last && stop - first < Slots; stop++) face[stop % Slots] = stop;
        return face;
    }

    internal static bool LateFace(float angle) => angle > AngleOf(Slots / 2);
}

internal readonly struct EraArt
{
    internal readonly string Texture;
    internal readonly float X, Y, Width, Height;
    private EraArt(string texture, float x, float y, float width, float height) { Texture = texture; X = x; Y = y; Width = width; Height = height; }

    private static EraArt Cut(string texture, float side, float tall, float px, float py, float width, float height) =>
        new EraArt(texture, px / side, py / tall, width / side, height / tall);

    private const string WoodFrame = "DFT_TextureSheet_WoodFrame_PC.psd:745bbb8a042218b4eb1c6deccf4ef260",
        ModeSelection = "ModeSelection_Background.psd:153b60cf4a80eeb43832f69a781538cc",
        ForgePaper = "Forge_Main_Paper.psd:64b6646e1c591d545885572fccd74259",
        Header = "HeaderAndBracket_Dynamic.psd:b44739ba53f5a8d4492a3efae01d3647",
        Arrows = "ArrowsCardCounts.psd:a8f9af7397c9b874482a9292a1cb0769",
        HeroTray = "HeroPicker_CreateDeck.psd:d97062b93eae0244cb379c09b374e9a6",
        Loading = "LoadingScreen.psd:b0afe330bc6311f4bac740cfafa6d6ab",
        ButtonWood = "Button_Frame_Wood_1x2.psd:cb18581e4f3e2994590437b980a39148";

    internal static readonly EraArt FrameTopMain = Cut(WoodFrame, 1024, 1024, 0, 0, 775, 62), FrameMain = Cut(WoodFrame, 1024, 1024, 0, 62, 775, 677),
        FrameTopSide = Cut(WoodFrame, 1024, 1024, 775, 0, 248, 62), FrameSide = Cut(WoodFrame, 1024, 1024, 775, 62, 248, 677);
    internal static readonly EraArt Velvet = Cut(ModeSelection, 1024, 1024, 90, 60, 800, 360);
    internal static readonly EraArt TrayVelvet = Cut(HeroTray, 1024, 1024, 46, 56, 572, 600);
    internal static readonly EraArt DarkWood = Cut(ForgePaper, 1024, 1024, 100, 830, 180, 60);
    internal static readonly EraArt PlateMiddle = Cut(Header, 512, 512, 0, 6, 512, 88), PlateLeft = Cut(Header, 512, 512, 18, 113, 118, 88),
        PlateRight = Cut(Header, 512, 512, 380, 113, 118, 88);
    internal static readonly EraArt Arrow = Cut(Arrows, 512, 512, 0, 6, 316, 276), Tag = Cut(ButtonWood, 512, 256, 72, 50, 358, 155);

    internal static readonly EraArt Doors = Cut(Loading, 1024, 1024, 3, 0, 1020, 574), Sign = Cut(Loading, 1024, 1024, 598, 650, 386, 368);

    internal EraArt Covering(float side, float tall, float shape)
    {
        float own = Width * side / (Height * tall), w = shape < own ? Width * shape / own : Width, h = shape > own ? Height * own / shape : Height;
        return new EraArt(Texture, X + (Width - w) / 2, Y + (Height - h) / 2, w, h);
    }

    internal static EraRect AroundArrow(EraRect rect, bool flipped)
    {
        const float wide = 254, tall = 216, left = 33, right = 29, above = 25, below = 35;
        float x = rect.Width / wide, y = rect.Height / tall;
        return new EraRect(rect.X - (flipped ? right : left) * x, rect.Y - below * y, rect.Width + (left + right) * x, rect.Height + (above + below) * y);
    }

    internal static EraArtPart[] Plate(string name, EraRect rect, int order)
    {
        float cap = rect.Height * 118f / 88f;
        return new[]
        {
            new EraArtPart(name + "Middle", PlateMiddle, new EraRect(rect.X + cap * .55f, rect.Y, rect.Width - cap * 1.1f, rect.Height), order),
            new EraArtPart(name + "Left", PlateLeft, new EraRect(rect.X, rect.Y, cap, rect.Height), order + 1),
            new EraArtPart(name + "Right", PlateRight, new EraRect(rect.Right - cap, rect.Y, cap, rect.Height), order + 1),
        };
    }

}

internal readonly struct EraArtPart
{
    internal readonly string Name;
    internal readonly EraArt Art;
    internal readonly EraRect Rect;
    internal readonly int Order;
    internal readonly float Shade;
    internal EraArtPart(string name, EraArt art, EraRect rect, int order, float shade = 1f) { Name = name; Art = art; Rect = rect; Order = order; Shade = shade; }
}

internal sealed class EraYearWheelLayout
{
    internal readonly List<EraArtPart> Art = new List<EraArtPart>();
    internal EraRect Title, ClockViewport, PrevButton, NextButton, YearPlate, YearBanner, LogoStage, DetailTitle, DetailText, PatchHeading, CtaButton, BackButton;
    internal EraRect DetailLogo, Subtitle, WithHeading;
    internal readonly Dictionary<int, EraRect> Companions = new Dictionary<int, EraRect>();
    internal EraRect Cell(int index, bool companion) => companion ? Companions[index] : LogoCells[index];
    internal readonly List<EraRect> LogoCells = new List<EraRect>();
    internal readonly List<EraRect> PatchCells = new List<EraRect>();
    internal float TitlePixels, YearBannerPixels, DetailTitlePixels, DetailTextPixels, PatchHeadingPixels, PatchPixels, Scale;
}

internal static class EraWheelLayout
{
    private const float DesignWidth = 1920f, DesignHeight = 1080f;
    internal const float HoverScale = 1.18f, ClockAspect = 434f / 308f;
    private const float TagHeight = 44f, TagGap = 8f, TagPad = 26f, TagLine = 24f;

    private readonly struct Box
    {
        internal readonly float X, Y, W, H;
        internal Box(float x, float y, float w, float h) { X = x; Y = y; W = w; H = h; }
    }

    internal static EraRect LogoArea(EraRect cell, float aspect)
    {
        const float share = .6f, most = .9f;
        float height = (float)Math.Sqrt(cell.Width * cell.Height * share / aspect), width = height * aspect;
        float fit = Math.Min(1f, Math.Min(cell.Width * most / width, cell.Height * most / height));
        width *= fit; height *= fit;
        return new EraRect(cell.CenterX - width / 2, cell.CenterY - height / 2, width, height);
    }

    internal static EraYearWheelLayout Plan(int setCount, IReadOnlyList<string> patches, float width, float height, IReadOnlyList<bool> companions, int release)
    {
        float scale = Math.Min(width / DesignWidth, height / DesignHeight), offsetX = (width - DesignWidth * scale) / 2, offsetY = (height - DesignHeight * scale) / 2;
        float Px(float design) => design * scale;
        var layout = new EraYearWheelLayout { Scale = scale };
        EraRect At(float x, float y, float w, float h) => new EraRect(offsetX + x * scale, height - offsetY - (y + h) * scale, w * scale, h * scale);
        void Draw(string name, EraArt art, float x, float y, float w, float h, int order = 0, float shade = 1f) =>
            layout.Art.Add(new EraArtPart(name, art, At(x, y, w, h), order, shade));
        float tall = Math.Max(1f, height / scale / DesignHeight);
        float Down(float y) => y * tall - DesignHeight / 2 * (tall - 1);
        void Fill(string name, EraArt art, float x, float y, float w, float h, float shade = 1f) => Draw(name, art, x, Down(y), w, h * tall, 0, shade);
        EraRect Spread(float x, float y, float w, float h) => At(x, Down(y + h / 2) - h / 2, w, h);
        void Plate(float centre, float y, float w, float h, float pixels)
        {
            float cap = h * 118f / 88f, x = centre - w / 2;
            layout.YearPlate = At(x, y, w, h);
            layout.Art.AddRange(EraArt.Plate("Plate", layout.YearPlate, 1));
            layout.YearBanner = At(x + cap * .6f, y + (h - pixels) / 2, w - cap * 1.2f, pixels);
            layout.YearBannerPixels = Px(pixels);
        }
        void Clock(float centre, float y, float h) => layout.ClockViewport = At(centre - h * ClockAspect / 2, y, h * ClockAspect, h);

        Draw("Ground", EraArt.DarkWood, -(width / scale - 1920) / 2, -(height / scale - 1080) / 2, width / scale, height / scale);
        Fill("VelvetMain", EraArt.TrayVelvet, 56, 128, 1412, 896);
        Fill("VelvetSide", EraArt.Velvet, 1510, 195, 360, 840, .5f);
        Fill("FrameTopMain", EraArt.FrameTopMain, 0, 0, 1470, 130);
        Fill("FrameTopSide", EraArt.FrameTopSide, 1470, 0, 450, 130);
        Fill("FrameMain", EraArt.FrameMain, 0, 130, 1470, 950);
        Fill("FrameSide", EraArt.FrameSide, 1470, 130, 450, 950);
        layout.Title = Spread(540, 44, 446, 28);
        layout.TitlePixels = Px(28);
        float grow = Math.Min(tall, 1.17f), top = Down(156), plate = top + 470 * grow - 28;
        Clock(761, top, 470 * grow);
        layout.PrevButton = At(224, top + 236 * grow - 56, 132, 112);
        layout.NextButton = At(1166, top + 236 * grow - 56, 132, 112);
        Plate(761, plate, 700, 72, 32);
        float room = Down(902) - plate - 84, logos = Math.Min(room, 220 * grow);
        var stage = new Box(92, plate + 84 + (room - logos) / 2, 1338, logos);
        layout.DetailLogo = Spread(1540, 216, 300, 170);
        layout.DetailTitle = Spread(1540, 394, 300, 72);

        layout.DetailText = Spread(1540, 474, 300, 78);
        layout.DetailTextPixels = Px(24);
        int rows = patches.Count > 4 ? 6 : 2;
        float first = rows == 6 ? 604 : 728;
        layout.PatchHeading = Spread(1540, first - 38, 300, 26);
        var tags = new Box(1540, Down(first + TagHeight) - TagHeight, 300, rows * TagHeight + (rows - 1) * TagGap);
        layout.CtaButton = Spread(1536, 918, 308, 80);
        layout.BackButton = Spread(52, 964, 176, 60);
        layout.LogoStage = At(stage.X, stage.Y, stage.W, stage.H);
        layout.DetailTitlePixels = Px(32);
        layout.PatchHeadingPixels = Px(22);
        layout.PatchPixels = Px(TagLine);

        const float gap = 18f, shape = 1.5f;
        float cellW = Math.Min(stage.H * shape, (stage.W - gap * (setCount - 1)) / setCount);
        float left = stage.X + (stage.W - setCount * cellW - (setCount - 1) * gap) / 2;
        for (int i = 0; i < setCount; i++) layout.LogoCells.Add(At(left + i * (cellW + gap), stage.Y, cellW, stage.H));

        if (companions.Any(value => value))
        {
            float start = plate + 86, h = Math.Min(286 * grow, Down(960) - start);
            layout.LogoStage = At(stage.X, start, stage.W, h);
            for (int i = 0; i < setCount; i++)
            {
                var cell = layout.LogoCells[i];
                float w = cell.Width / scale, center = (cell.CenterX - layout.LogoStage.X) / scale + stage.X;
                layout.LogoCells[i] = At(center - .42f*w, start, .84f*w, .55f*h);
                if (companions[i]) layout.Companions[i] = At(center - .33f*w, start + .64f*h, .66f*w, .36f*h);
            }
        }

        if (release > 0 && release < patches.Count)
        {
            layout.DetailLogo = Spread(1540, 196, 300, 126);
            layout.DetailTitle = Spread(1540, 325, 300, 64);
            layout.DetailTitlePixels = Px(27);
            layout.Subtitle = Spread(1540, 391, 300, 55);
            layout.DetailText = Spread(1540, 449, 300, 63);
            layout.DetailTextPixels = Px(23);
            layout.PatchPixels = Px(23);
            float y = Down(522);
            layout.PatchHeading = At(1540, y, 300, 34);
            y += 40;
            void Group(int begin, int end)
            {
                for (int i = begin; i < end; )
                {
                    bool Long(int index) => TextWidth(patches[index], 23) + 36 > 146;
                    bool pair = i + 1 < end && !Long(i) && !Long(i + 1);
                    if (pair)
                    {
                        layout.PatchCells.Add(At(1540, y, 146, 40));
                        layout.PatchCells.Add(At(1694, y, 146, 40));
                    }
                    else
                    {
                        float w = Long(i) ? 268 : 146;
                        layout.PatchCells.Add(At(1690 - w / 2, y, w, 40));
                    }
                    y += 46;
                    i += pair ? 2 : 1;
                }
            }
            Group(0, release);
            layout.WithHeading = At(1540, y, 300, 52);
            y += 58;
            Group(release, patches.Count);
            return layout;
        }

        var widths = patches.Select(patch => Math.Min(tags.W, TextWidth(patch, TagLine) + 2 * TagPad)).ToList();
        float line = tags.Y;
        for (int i = 0; i < widths.Count;)
        {
            int end = i + 1;
            float row = widths[i];
            while (end < widths.Count && row + TagGap + widths[end] <= tags.W) row += TagGap + widths[end++];
            float x = tags.X + (tags.W - row) / 2;
            for (; i < end; i++) { layout.PatchCells.Add(At(x, line, widths[i], TagHeight)); x += widths[i] + TagGap; }
            line += TagHeight + TagGap;
        }
        return layout;
    }

    internal static float TextWidth(string text, float line) =>
        text.Sum(c => c == '.' || c == ' ' ? .28f : char.IsUpper(c) || char.IsDigit(c) ? .66f : .52f) * line;
}
