using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;

namespace Four;

internal static class Art
{
    internal static IBrush Color(string hex) => Brush.Parse(hex);

    public static readonly IBrush Ink = Color("#1D1C43"), Blue = Color("#453BE1"), Dark = Color("#302E99"),
        Gold = Color("#FFD34A"), Red = Color("#FF6860"), Cream = Color("#FFF8EA"), Pale = Color("#D6D4FF"),
        Orange = Color("#F79B23"), Scarlet = Color("#D73E51"), White = Brushes.White;

    public static Pen Stroke(double width, IBrush? brush = null) =>
        new(brush ?? Ink, width) { LineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };

    public static void Star(DrawingContext dc, double x, double y, double r, IBrush fill, int count = 4)
    {
        var path = new StreamGeometry();
        using (var ctx = path.Open())
        {
            ctx.BeginFigure(new(x, y-r), true);
            for (int i = 1; i < count*2; i++)
            {
                double a = i * Math.PI / count;
                double length = i % 2 == 0 ? r : r * (count == 4 ? .34 : .53);
                ctx.LineTo(new(x+Math.Sin(a)*length, y-Math.Cos(a)*length));
            }
            ctx.EndFigure(true);
        }
        dc.DrawGeometry(fill, null, path);
    }

    public static void Chip(DrawingContext dc, int side, double x, double y, double radius, bool face = false)
    {
        using var transform = dc.PushTransform(Matrix.CreateScale(radius/30, radius/30) * Matrix.CreateTranslation(x, y));
        var dark = side == 1 ? Scarlet : Orange;
        var fill = side == 1 ? Red : Gold;
        dc.DrawEllipse(dark, Stroke(2.6), new(), 29, 29);
        dc.DrawEllipse(fill, null, new(0,-2.5), 27.4, 25.7);
        dc.DrawGeometry(null, Stroke(2.6, Cream), Geometry.Parse("M-19,-12 Q-15,-19 -7,-21"));
        if (face)
        {
            dc.DrawEllipse(Ink, null, new(-8,-4), 2.55,5);
            if (side == 1) dc.DrawEllipse(Ink, null, new(8,-4), 2.55,5);
            else dc.DrawGeometry(null,Stroke(2.5),Geometry.Parse("M5,-3 L11,-5 6,-8"));
            dc.DrawGeometry(null, Stroke(2.4), Geometry.Parse("M-8,5 C-6,14 6,14 8,5"));
            var blush = Color("#58CC2844");
            dc.DrawEllipse(blush,null,new(-15,3),3.7,1.9);
            dc.DrawEllipse(blush,null,new(15,3),3.7,1.9);
        }
        else if (side == 1) dc.DrawEllipse(null, Stroke(4.2, Ink), new(0,-1), 9,9);
        else Star(dc,0,-1,15,Ink,5);
    }

    public static void Rays(DrawingContext d, Point center, double radius)
    {
        var rays = new StreamGeometry();
        Point Edge(double a) => new(center.X + radius*Math.Cos(a), center.Y + radius*Math.Sin(a));
        using (var ctx = rays.Open())
        {
            for (int i = 0; i < 16; i++)
            {
                double a = i * Math.PI / 8;
                ctx.BeginFigure(center, true);
                ctx.LineTo(Edge(a));
                ctx.LineTo(Edge(a + .17));
                ctx.EndFigure(true);
            }
        }
        d.DrawGeometry(Color("#10FFFFFF"), null, rays);
    }

    public static void Dots(DrawingContext d, int x, int y, int width, int height)
    {
        var fill = Color("#35302E99");
        for (int j=0; j<height; j+=12)
        for (int i=0; i<width; i+=12)
        {
            double radius = 3.8 * (1 - (x == 0 ? i : width-i)/(double)width)
                                * (1 - (y == 0 ? j : height-j)/(double)height);
            if (radius > .55) d.DrawEllipse(fill, null, new(x+i, y+j), radius, radius);
        }
    }

    public static void Back(DrawingContext dc, double w, double h)
    {
        dc.DrawRectangle(Blue, Stroke(3), new(2,2,w-4,h-4), 22,22);
    }

    public static void Mascots(DrawingContext dc, bool sparks = true)
    {
        using (dc.PushTransform(Matrix.CreateRotation(-16 * Math.PI / 180, new(80,113))))
            Chip(dc,1,80,113,69,true);
        using (dc.PushTransform(Matrix.CreateRotation(16 * Math.PI / 180, new(180,82))))
            Chip(dc,2,180,82,62,true);
        Star(dc,77,21,17,Cream);
        if (sparks)
        {
            Star(dc,206,167,22,Gold);
            Star(dc,240,144,9,Cream);
        }
        dc.DrawLine(Stroke(5,Cream), new(20,40),new(8,29));
        dc.DrawLine(Stroke(5,Cream),new(37,30),new(30,12));
    }
}

public sealed class Poster : Control
{
    public override void Render(DrawingContext d)
    {
        using var clip = d.PushClip(new Rect(Bounds.Size));
        d.DrawRectangle(Art.Blue, null, new Rect(Bounds.Size));
        double scale = Math.Min(Bounds.Width/1080, Bounds.Height/700);
        if (scale <= 0) return;
        using var fit = d.PushTransform(Matrix.CreateScale(scale,scale) *
            Matrix.CreateTranslation((Bounds.Width-1080*scale)/2, (Bounds.Height-700*scale)/2));
        Art.Rays(d, new(279,393), 2400);
        Art.Dots(d,0,0,235,142);
        Art.Dots(d,865,555,220,150);
        Art.Star(d,44,300,17,Art.Cream);
        Art.Star(d,509,210,25,Art.Gold);
        Art.Star(d,535,179,10,Art.Cream);
        Art.Star(d,100,67,16,Art.Gold);
        Art.Star(d,468,381,16,Art.Cream);
        Art.Star(d,505,411,8,Art.Cream);
        Art.Star(d,94,435,23,Art.Gold);
        Art.Star(d,56,462,9,Art.Cream);
        Art.Star(d,1009,74,20,Art.Gold);
        Art.Star(d,1040,52,9,Art.Cream);
        Art.Star(d,1000,641,16,Art.Cream);
        var font = new Typeface((FontFamily)this.FindResource("TitleFont")!);
        void Title(string text, double size, double x, double y, IBrush brush)
        {
            var type = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, font, size, brush);
            if (type.BuildGeometry(new Point(x,y)) is not { } path) return;
            using (d.PushTransform(Matrix.CreateTranslation(1,9)))
                d.DrawGeometry(Art.Ink, Art.Stroke(8), path);
            d.DrawGeometry(brush,Art.Stroke(5), path);
        }
        using (d.PushTransform(Matrix.CreateRotation(-.1, new(280,185))))
        {
            Title("Четыре", 118, 45, 50, Art.Cream);
            Title("в ряд", 133, 101, 153, Art.Gold);
        }
        using (d.PushTransform(Matrix.CreateRotation(-.15, new(248,570))))
        {
            var frame = new Rect(-17,479,550,480);
            d.DrawRectangle(Art.Dark,Art.Stroke(6),frame.Translate(new(5,10)),30,30);
            d.DrawRectangle(Art.Pale,Art.Stroke(5),frame,30,30);
            int[,] sample = { { 0,0,0,0,0,2,0 }, { 0,2,1,2,1,1,0 }, { 1,1,2,1,2,2,1 }, { 1,2,1,1,2,1,2 }, { 2,1,2,1,2,1,2 }, { 1,1,2,2,1,2,1 } };
            for (int row=0; row<6; row++)
            for (int col=0; col<7; col++)
            {
                double x = 33+col*75, y = 532+row*75;
                d.DrawEllipse(Art.Dark,Art.Stroke(3),new(x,y),31,31);
                if (sample[row,col] != 0) Art.Chip(d,sample[row,col],x,y,31);
            }
        }
        using var mascots = d.PushTransform(Matrix.CreateScale(1.26,1.26) * Matrix.CreateTranslation(123,303));
        Art.Mascots(d, false);
    }
}

public sealed class Banner : Control
{
    public override void Render(DrawingContext d)
    {
        Art.Back(d,645,255);
        using var clip = d.PushClip(new RoundedRect(new Rect(3,3,639,249),20));
        Art.Rays(d, new(508,130), 650);
        Art.Dots(d,0,0,138,88);
        using var transform = d.PushTransform(Matrix.CreateScale(.86,.86) * Matrix.CreateTranslation(420,38));
        Art.Mascots(d);
    }
}

public sealed class Waiting : Control
{
    public override void Render(DrawingContext d)
    {
        d.DrawEllipse(Art.Color("#ECE9FF"),null,new(62,74),50,6);
        using (d.PushTransform(Matrix.CreateRotation(-.09, new(60,42))))
        {
            d.DrawRectangle(Art.Dark,Art.Stroke(2.5),new(17,17,88,56),9,9);
            d.DrawRectangle(Art.Pale,Art.Stroke(2.5),new(17,13,88,55),9,9);
            for (int i=0; i<6; i++)
            {
                double x = 35+26*(i%3), y = 28+25*(i/3);
                d.DrawEllipse(Art.Cream,Art.Stroke(2),new(x,y),10,10);
                if (i >= 3) Art.Chip(d,i%2+1,x,y,10);
            }
        }
        Art.Star(d,10,12,9,Art.Blue);
        Art.Star(d,115,40,9,Art.Gold);
        Art.Star(d,110,55,4,Art.Blue);
    }
}

public sealed class Talk : Control
{
    public override void Render(DrawingContext d)
    {
        d.DrawGeometry(Art.Pale,Art.Stroke(3),Geometry.Parse("M90,30 H124 Q150,30 150,56 V65 Q150,84 133,85 L135,104 112,87 H88 Q64,87 64,64 V55 Q64,30 90,30 Z"));
        d.DrawGeometry(Art.Gold,Art.Stroke(3),Geometry.Parse("M31,8 H78 Q103,8 103,31 V48 Q103,70 78,70 H50 L21,89 24,69 Q4,66 4,47 V33 Q4,8 31,8 Z"));
        for(int i=0;i<3;i++) d.DrawEllipse(Art.Ink,null,new(32+i*21,39),5,5);
        Art.Star(d,124,14,12,Art.Blue);
    }
}

public sealed class Medal : Control
{
    public bool Earned { get; init; }
    public int Award { get; init; }

    public override void Render(DrawingContext d)
    {
        var ink = Earned ? Art.Ink : Art.Color("#878298");
        var stroke = Art.Stroke(2,ink);
        var ribbon = Earned ? Art.Red : Art.Color("#D5D1DE");
        d.DrawGeometry(ribbon,stroke,Geometry.Parse("M10,24 L5,43 14,39 19,47 24,28 Z M32,24 L37,43 28,39 23,47 18,28 Z"));
        d.DrawEllipse(Earned ? Art.Gold : Art.Color("#F1EFF6"),stroke,new(21,19),17,17);
        if (Award == 0) Art.Star(d,21,19,12,ink,5);
        if (Award == 1)
        {
            d.DrawRectangle(null,stroke,new(11,14,20,13),4,4);
            d.DrawLine(stroke,new(21,14),new(21,9));
            d.DrawEllipse(ink,null,new(17,20),1.5,2);
            d.DrawEllipse(ink,null,new(25,20),1.5,2);
        }
        if (Award == 2) d.DrawGeometry(ink, null, Geometry.Parse("M24,6 L12,21 H20 L17,32 30,16 H22 Z"));
        if (Award == 3) d.DrawGeometry(ink, null, Geometry.Parse("M10,13 L16,18 21,10 26,18 32,13 29,26 H13 Z"));
    }
}

public sealed class Logo : Control
{
    public override void Render(DrawingContext d)
    {
        for (int i=0; i<4; i++) Art.Chip(d,i is 1 or 2 ? 2 : 1,14+25*(i%2),14+25*(i/2),12);
    }
}

public sealed class Token : Control
{
    public int Side { get; set; } = 1;
    public override void Render(DrawingContext d) => Art.Chip(d,Side,20,Bounds.Height/2,19);
}

public sealed class PlayField : Control
{
    public event Action<int>? Selected;
    private Match? game;
    private int hover = -1;
    private static readonly IBrush Highlight = Art.Color("#47FFFFFF");
    private static readonly IBrush KeyColor = Art.Color("#534E70");
    private static readonly Cursor Hand = new(StandardCursorType.Hand);
    private readonly Stopwatch fall = new();
    private double offset;
    private bool framePending;

    public void Show(Match? match)
    {
        bool animate = match != null && match.Info.Id == game?.Info.Id && match.Moves == game.Moves + 1;
        if (match?.Info.Id != game?.Info.Id || match?.Last != game?.Last)
        {
            fall.Reset();
            offset = 0;
        }
        game = match;
        Cursor = CanPlay(hover) ? Hand : Cursor.Default;
        if (animate)
        {
            fall.Restart();
            if (!framePending) AnimateDrop(TimeSpan.Zero);
        }
        InvalidateVisual();
    }

    private void AnimateDrop(TimeSpan _)
    {
        framePending = false;
        if (!fall.IsRunning || game == null) return;
        double t = Math.Min(1, fall.Elapsed.TotalMilliseconds / 285);
        // Accelerate to the landing point, then bounce once.
        double bounce = (t - .75) * 4;
        offset = t < .75 ? -(game.Last/7+1)*73*(1 - t*t/.5625) : -32*bounce*(1-bounce);
        InvalidateVisual();
        if (t < 1 && TopLevel.GetTopLevel(this) is { } window)
        {
            framePending = true;
            window.RequestAnimationFrame(AnimateDrop);
        }
        else fall.Stop();
    }

    private bool CanPlay(int c) => game is { Turn: > 0 } && game.Turn == game.Seat && (uint)c < 7 && game.Cells[c] == 0;
    private int Column(PointerEventArgs e) => Math.Clamp((int)((e.GetPosition(this).X - 14)/73),0,6);

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        int column = Column(e);
        if (hover == column) return;
        hover = column;
        Cursor = CanPlay(hover) ? Hand : Cursor.Default;
        InvalidateVisual();
    }

    protected override void OnPointerExited(PointerEventArgs e) { hover = -1; InvalidateVisual(); }
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && CanPlay(Column(e))) Selected?.Invoke(Column(e));
    }

    public override void Render(DrawingContext d)
    {
        if (game == null) return;
        bool preview = CanPlay(hover);
        var font = new Typeface((FontFamily)this.FindResource("TitleFont")!);
        for (int c=0; c<7; c++)
        {
            bool selected = preview && c == hover;
            var center = new Point(51+c*73,14);
            if (selected) d.DrawEllipse(Art.Gold,Art.Stroke(2),center,13,13);
            var digit = new FormattedText((c+1).ToString(), CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight, font, 17, selected ? Art.Ink : KeyColor);
            d.DrawText(digit,new(center.X-digit.Width/2,center.Y-digit.Height/2));
        }
        using var board = d.PushTransform(Matrix.CreateTranslation(0,31));
        d.DrawRectangle(Art.Dark,Art.Stroke(3),new(2,8,536,458),28,28);
        d.DrawRectangle(Art.Blue,Art.Stroke(3),new(2,2,536,456),28,28);
        if (preview) d.DrawRectangle(Highlight,null,new(15+hover*73,7,72,446),36,36);
        for(int i=0;i<42;i++)
        {
            double x = 51+(i%7)*73, y = 48+(i/7)*73;
            d.DrawEllipse(Art.Dark,Art.Stroke(2),new(x,y),30,30);
            d.DrawEllipse(Art.Cream,null,new(x,y+2.6),28.6,26.3);
            if(game.Cells[i]!=0 && game.Last!=i) Art.Chip(d,game.Cells[i],x,y,30);
            if(game.Line.Contains(i)) d.DrawEllipse(null,Art.Stroke(4,Art.White),new(x,y),33,33);
        }
        if (preview && !fall.IsRunning)
        {
            int landing = hover;
            while (landing + 7 < game.Cells.Length && game.Cells[landing+7] == 0) landing += 7;
            using var ghost = d.PushOpacity(.42);
            Art.Chip(d,game.Seat,51+hover*73,48+landing/7*73,27);
        }
        if(game.Last>=0)
        {
            int i = game.Last;
            double x = 51+(i%7)*73, y = 48+(i/7)*73+offset;
            using var clip = d.PushClip(new Rect(0,0,540,468));
            Art.Chip(d,game.Cells[i],x,y,30);
            if(game.Result == null) d.DrawEllipse(null,Art.Stroke(2.5,Art.White),new(x,y),23,23);
        }
    }
}
