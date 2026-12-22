using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Four;

internal static class Art
{
    internal static Brush Color(string hex)
    {
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        brush.Freeze();
        return brush;
    }

    public static readonly Brush Ink = Color("#211F40"), Blue = Color("#4B46DB"), Dark = Color("#302E99"),
        Gold = Color("#FFCE43"), Red = Color("#FF6860"), Cream = Color("#FFF8EA"), Pale = Color("#D6D4FF"),
        Orange = Color("#F79B23"), Scarlet = Color("#D73E51"), White = Brushes.White;

    public static Pen Stroke(double width, Brush? brush = null) =>
        new(brush ?? Ink, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };

    public static void Star(DrawingContext dc, double x, double y, double r, Brush fill, int count = 4)
    {
        var path = new StreamGeometry();
        using (var ctx = path.Open())
        {
            ctx.BeginFigure(new(x, y-r), true, true);
            for (int i = 1; i < count*2; i++)
            {
                double a = i * Math.PI / count;
                double length = i % 2 == 0 ? r : r * (count == 4 ? .34 : .53);
                ctx.LineTo(new(x+Math.Sin(a)*length, y-Math.Cos(a)*length), true, false);
            }
        }
        dc.DrawGeometry(fill, null, path);
    }

    public static void Chip(DrawingContext dc, int side, double x, double y, double radius, bool face = false)
    {
        dc.PushTransform(new TranslateTransform(x, y));
        dc.PushTransform(new ScaleTransform(radius/30, radius/30));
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
        }
        else if (side == 1) dc.DrawEllipse(null, Stroke(4.2, Ink), new(0,-1), 9,9);
        else Star(dc,0,-1,15,Ink,5);
        dc.Pop();
        dc.Pop();
    }

    public static void Back(DrawingContext dc, double w, double h)
    {
        dc.DrawRoundedRectangle(Blue, Stroke(3), new(2,2,w-4,h-4), 22,22);
    }

    public static void Mascots(DrawingContext dc, bool sparks = true)
    {
        dc.PushTransform(new RotateTransform(-16,80,113));
        Chip(dc,1,80,113,69,true);
        dc.Pop();
        dc.PushTransform(new RotateTransform(16,180,82));
        Chip(dc,2,180,82,62,true);
        dc.Pop();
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

public sealed class Poster : FrameworkElement
{
    protected override void OnRender(DrawingContext d)
    {
        Art.Back(d,538,636);
        d.PushClip(new RectangleGeometry(new(3,3,532,630),20,20));
        var font = new Typeface((FontFamily)FindResource("TitleFont"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        void Title(string text, double size, double x, double y, Brush brush)
        {
            var type = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, font, size, brush, 1);
            var path = type.BuildGeometry(new Point(x,y));
            d.PushTransform(new TranslateTransform(0,7));
            d.DrawGeometry(Art.Ink, Art.Stroke(6), path);
            d.Pop();
            d.DrawGeometry(brush,Art.Stroke(4), path);
        }
        d.PushTransform(new RotateTransform(-6,270,180));
        Title("Четыре", 111, 47, 34, Art.Cream);
        Title("в ряд", 124, 93, 135, Art.Gold);
        d.Pop();
        Art.Star(d,48,215,19,Art.Cream);
        Art.Star(d,471,179,27,Art.Cream);
        Art.Star(d,497,145,10,Art.Gold);
        Art.Star(d,70,55,15,Art.Gold);
        Art.Star(d,416,310,21,Art.Gold);
        Art.Star(d,56,367,20,Art.Cream);
        d.PushTransform(new RotateTransform(-10,260,500));
        var frame = new Rect(22,406,510,325);
        d.DrawRoundedRectangle(Art.Pale,Art.Stroke(5),frame,28,28);
        int[,] sample = { { 0,0,0,0,2,0,0 }, { 0,2,1,2,1,1,0 }, { 1,1,2,1,2,2,1 }, { 1,2,1,1,2,1,2 } };
        for (int row=0; row<4; row++)
        for (int col=0; col<7; col++)
        {
            double x = 70+col*69, y = 455+row*69;
            d.DrawEllipse(Art.Dark,Art.Stroke(3),new(x,y),29,29);
            if (sample[row,col] != 0) Art.Chip(d,sample[row,col],x,y,29);
        }
        d.Pop();
        d.PushTransform(new TranslateTransform(118,265));
        d.PushTransform(new ScaleTransform(1.1,1.1));
        Art.Mascots(d, false);
        d.Pop();
        d.Pop();
        d.Pop();
    }
}

public sealed class Banner : FrameworkElement
{
    protected override void OnRender(DrawingContext d)
    {
        Art.Back(d,645,255);
        d.PushTransform(new TranslateTransform(375,30));
        Art.Mascots(d);
        d.Pop();
    }
}

public sealed class Talk : FrameworkElement
{
    protected override void OnRender(DrawingContext d)
    {
        d.DrawGeometry(Art.Pale,Art.Stroke(3),Geometry.Parse("M90,30 H124 Q150,30 150,56 V65 Q150,84 133,85 L135,104 112,87 H88 Q64,87 64,64 V55 Q64,30 90,30 Z"));
        d.DrawGeometry(Art.Gold,Art.Stroke(3),Geometry.Parse("M31,8 H78 Q103,8 103,31 V48 Q103,70 78,70 H50 L21,89 24,69 Q4,66 4,47 V33 Q4,8 31,8 Z"));
        for(int i=0;i<3;i++) d.DrawEllipse(Art.Ink,null,new(32+i*21,39),5,5);
        Art.Star(d,124,14,12,Art.Blue);
    }
}

public sealed class Logo : FrameworkElement
{
    protected override void OnRender(DrawingContext d)
    {
        for (int i=0; i<4; i++) Art.Chip(d,i is 1 or 2 ? 2 : 1,14+25*(i%2),14+25*(i/2),12);
    }
}

public sealed class Token : FrameworkElement
{
    public int Side { get; set; } = 1;
    protected override void OnRender(DrawingContext d) => Art.Chip(d,Side,20,ActualHeight/2,19);
}

public sealed class PlayField : FrameworkElement
{
    public event Action<int>? Selected;
    private Match? game;
    private int hover = -1;
    private static readonly DependencyProperty Fall = DependencyProperty.Register("Fall",typeof(double),typeof(PlayField),
        new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));

    public void Show(Match? match)
    {
        bool animate = match != null && match.Info.Id == game?.Info.Id && match.Moves == game.Moves + 1;
        game = match;
        if (animate && SystemParameters.ClientAreaAnimation)
        {
            var drop = new DoubleAnimation(-(match!.Last/7+1)*73,0,TimeSpan.FromMilliseconds(285))
                { EasingFunction = new BounceEase { Bounces=1, Bounciness=3, EasingMode=EasingMode.EaseOut } };
            BeginAnimation(Fall,drop);
        }
        else if (game?.Last is null or -1) BeginAnimation(Fall,null);
        InvalidateVisual();
    }

    private bool CanPlay(int c) => game is { Turn: > 0 } && game.Turn == game.Seat && (uint)c < 7 && game.Cells[c] == 0;
    private int Column(MouseEventArgs e) => Math.Clamp((int)((e.GetPosition(this).X - 14)/73),0,6);

    protected override void OnMouseMove(MouseEventArgs e)
    {
        hover = Column(e);
        Cursor = CanPlay(hover) ? Cursors.Hand : Cursors.Arrow;
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e) { hover = -1; InvalidateVisual(); }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (CanPlay(Column(e))) Selected?.Invoke(Column(e));
    }

    protected override void OnRender(DrawingContext d)
    {
        if (game == null) return;
        d.DrawRoundedRectangle(Art.Dark,Art.Stroke(3),new(2,8,536,458),28,28);
        d.DrawRoundedRectangle(Art.Blue,Art.Stroke(3),new(2,2,536,456),28,28);
        if (CanPlay(hover)) d.DrawRoundedRectangle(Art.Color("#47FFFFFF"),null,new(15+hover*73,7,72,446),36,36);
        for(int i=0;i<42;i++)
        {
            double x = 51+(i%7)*73, y = 48+(i/7)*73;
            d.DrawEllipse(Art.Dark,Art.Stroke(2),new(x,y),30,30);
            d.DrawEllipse(Art.Cream,null,new(x,y+2.6),28.6,26.3);
            if(game.Cells[i]!=0 && game.Last!=i) Art.Chip(d,game.Cells[i],x,y,30);
            if(game.Line.Contains(i)) d.DrawEllipse(null,Art.Stroke(4,Art.White),new(x,y),33,33);
        }
        if(game.Last>=0)
        {
            int i = game.Last;
            double x = 51+(i%7)*73, y = 48+(i/7)*73+(double)GetValue(Fall);
            d.PushClip(new RectangleGeometry(new Rect(0,0,540,468)));
            Art.Chip(d,game.Cells[i],x,y,30);
            if(game.Result == null) d.DrawEllipse(null,Art.Stroke(2.5,Art.White),new(x,y),23,23);
            d.Pop();
        }
    }
}
