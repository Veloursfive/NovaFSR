using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace NovaFSR
{
    public static class TitaniumPalette
    {
        public static readonly SolidColorBrush Ink = Freeze(Color.FromRgb(0x23, 0x24, 0x23));
        public static readonly SolidColorBrush InkSoft = Freeze(Color.FromRgb(0x3E, 0x40, 0x3E));
        public static readonly SolidColorBrush Muted = Freeze(Color.FromRgb(0x4C, 0x4E, 0x4D));
        public static readonly SolidColorBrush LabelGray = Freeze(Color.FromRgb(0x55, 0x57, 0x52));
        public static readonly SolidColorBrush PopOrange = Freeze(Color.FromRgb(0xF5, 0x5B, 0x19));
        public static readonly SolidColorBrush PopOrangeDark = Freeze(Color.FromRgb(0xBC, 0x39, 0x00));
        public static readonly SolidColorBrush PopOrangeHover = Freeze(Color.FromRgb(0xAD, 0x35, 0x00));
        public static readonly SolidColorBrush LcdAmber = Freeze(Color.FromRgb(0xFF, 0xB8, 0x60));
        public static readonly SolidColorBrush LcdAmberStrong = Freeze(Color.FromRgb(0xFF, 0xB4, 0x5F));
        public static readonly SolidColorBrush LcdAmberDim = Freeze(Color.FromRgb(0xE5, 0xB9, 0x7D));
        public static readonly SolidColorBrush LcdRed = Freeze(Color.FromRgb(0xFF, 0x7A, 0x6E));
        public static readonly SolidColorBrush LcdGreen = Freeze(Color.FromRgb(0x9A, 0xE6, 0x8F));
        public static readonly SolidColorBrush ChassisBorder = Freeze(Color.FromRgb(0x9A, 0x9C, 0x98));
        public static readonly SolidColorBrush SeamDark = Freeze(Color.FromRgb(0xA6, 0xA8, 0xA4));
        public static readonly SolidColorBrush SeamLight = Freeze(Color.FromArgb(0x99, 0xFF, 0xFF, 0xFF));
        public static readonly SolidColorBrush EngravedLine = Freeze(Color.FromRgb(0xAE, 0xAF, 0xAB));
        public static readonly SolidColorBrush PowerText = Freeze(Color.FromRgb(0x28, 0x16, 0x06));
        public static readonly SolidColorBrush WhiteSoft = Freeze(Color.FromArgb(0xD8, 0xFF, 0xFF, 0xFF));

        public static SolidColorBrush Freeze(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        public static SolidColorBrush Hex(string hex)
        {
            var c = (Color)ColorConverter.ConvertFromString(hex);
            return Freeze(c);
        }

        public static LinearGradientBrush Grad(string c1, string c2, double x1, double y1, double x2, double y2)
        {
            var g = new LinearGradientBrush(
                (Color)ColorConverter.ConvertFromString(c1),
                (Color)ColorConverter.ConvertFromString(c2),
                new Point(x1, y1), new Point(x2, y2));
            g.Freeze();
            return g;
        }

        public static LinearGradientBrush ChassisBrush()
        {
            // 121deg warm titanium silver gradient: #EDEDEB -> 49% #DFDFDC -> #CDCECA
            var g = new LinearGradientBrush
            {
                StartPoint = new Point(0.0, 0.0),
                EndPoint = new Point(0.86, 0.52)
            };
            g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#EDEDEB"), 0.0));
            g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#DFDFDC"), 0.49));
            g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#CDCECA"), 1.0));
            g.Freeze();
            return g;
        }

        public static LinearGradientBrush KeycapBrush()
        {
            var g = new LinearGradientBrush
            {
                StartPoint = new Point(0.0, 0.0),
                EndPoint = new Point(0.35, 1.0)
            };
            g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#F9F9F6"), 0.0));
            g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#EBECE9"), 0.54));
            g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#DEDFDB"), 1.0));
            g.Freeze();
            return g;
        }

        public static LinearGradientBrush KeycapHoverBrush()
        {
            var g = new LinearGradientBrush
            {
                StartPoint = new Point(0.0, 0.0),
                EndPoint = new Point(0.35, 1.0)
            };
            g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#FFFFFF"), 0.0));
            g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#F2F3F0"), 0.54));
            g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#E4E5E1"), 1.0));
            g.Freeze();
            return g;
        }

        public static LinearGradientBrush KeycapPressedBrush()
        {
            var g = new LinearGradientBrush
            {
                StartPoint = new Point(0.0, 0.0),
                EndPoint = new Point(0.0, 1.0)
            };
            g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#DEDFD9"), 0.0));
            g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#EBECE9"), 1.0));
            g.Freeze();
            return g;
        }

        public static LinearGradientBrush OrangeRunBrush()
        {
            var g = new LinearGradientBrush
            {
                StartPoint = new Point(0.0, 0.0),
                EndPoint = new Point(0.0, 1.0)
            };
            g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#FF8A4B"), 0.0));
            g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#F55B19"), 1.0));
            g.Freeze();
            return g;
        }

        public static LinearGradientBrush OrangeRunHoverBrush()
        {
            var g = new LinearGradientBrush
            {
                StartPoint = new Point(0.0, 0.0),
                EndPoint = new Point(0.0, 1.0)
            };
            g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#FF9961"), 0.0));
            g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#FA6927"), 1.0));
            g.Freeze();
            return g;
        }

        public static LinearGradientBrush LcdBgBrush()
        {
            var g = new LinearGradientBrush
            {
                StartPoint = new Point(0.0, 0.0),
                EndPoint = new Point(0.28, 1.0)
            };
            g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#2D2E2B"), 0.0));
            g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#161815"), 0.61));
            g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#20211F"), 1.0));
            g.Freeze();
            return g;
        }
    }

    public static class TitaniumTextures
    {
        private static BitmapSource _knurledRing;
        private static BitmapSource _anisotropicFace;
        private static DrawingBrush _brushedMetal;
        private static DrawingBrush _lcdDots;
        private static DrawingBrush _ventTile;

        public static DrawingBrush GetBrushedMetalBrush()
        {
            if (_brushedMetal != null) return _brushedMetal;

            var group = new DrawingGroup();
            // Subtle horizontal micro-grain (3px + 4px blended low contrast to prevent moire)
            group.Children.Add(new GeometryDrawing(
                TitaniumPalette.Freeze(Color.FromArgb(0x07, 0x00, 0x00, 0x00)),
                null, new RectangleGeometry(new Rect(0, 0, 1, 0.6))));
            group.Children.Add(new GeometryDrawing(
                TitaniumPalette.Freeze(Color.FromArgb(0x13, 0xFF, 0xFF, 0xFF)),
                null, new RectangleGeometry(new Rect(0, 2.3, 1, 0.55))));
            group.Children.Add(new GeometryDrawing(
                TitaniumPalette.Freeze(Color.FromArgb(0x05, 0x00, 0x00, 0x00)),
                null, new RectangleGeometry(new Rect(0, 3.0, 1, 0.6))));

            var brush = new DrawingBrush(group)
            {
                TileMode = TileMode.Tile,
                Viewport = new Rect(0, 0, 1, 4),
                ViewportUnits = BrushMappingMode.Absolute,
                Viewbox = new Rect(0, 0, 1, 4),
                ViewboxUnits = BrushMappingMode.Absolute,
                Opacity = 0.72
            };
            brush.Freeze();
            _brushedMetal = brush;
            return brush;
        }

        public static DrawingBrush GetLcdDotGridBrush()
        {
            if (_lcdDots != null) return _lcdDots;

            var group = new DrawingGroup();
            group.Children.Add(new GeometryDrawing(
                TitaniumPalette.Freeze(Color.FromArgb(0x18, 0xFE, 0xB0, 0x60)),
                null,
                new EllipseGeometry(new Point(0.8, 0.8), 0.65, 0.65)));

            var brush = new DrawingBrush(group)
            {
                TileMode = TileMode.Tile,
                Viewport = new Rect(0, 0, 3, 3),
                ViewportUnits = BrushMappingMode.Absolute,
                Viewbox = new Rect(0, 0, 3, 3),
                ViewboxUnits = BrushMappingMode.Absolute
            };
            brush.Freeze();
            _lcdDots = brush;
            return brush;
        }

        public static DrawingBrush GetVentTileBrush()
        {
            if (_ventTile != null) return _ventTile;

            var group = new DrawingGroup();
            // Lower white specular rim
            group.Children.Add(new GeometryDrawing(
                TitaniumPalette.Freeze(Color.FromRgb(0xFD, 0xFD, 0xFB)),
                null,
                new EllipseGeometry(new Point(4.0, 5.15), 2.15, 2.05)));
            // Outer beveled dark collar
            group.Children.Add(new GeometryDrawing(
                TitaniumPalette.Freeze(Color.FromRgb(0x5D, 0x60, 0x5D)),
                null,
                new EllipseGeometry(new Point(4.0, 4.0), 2.05, 2.05)));
            // Deep hole center
            group.Children.Add(new GeometryDrawing(
                TitaniumPalette.Freeze(Color.FromRgb(0x26, 0x27, 0x26)),
                null,
                new EllipseGeometry(new Point(4.0, 3.85), 1.55, 1.55)));

            var brush = new DrawingBrush(group)
            {
                TileMode = TileMode.Tile,
                Viewport = new Rect(0, 0, 9, 9),
                ViewportUnits = BrushMappingMode.Absolute,
                Viewbox = new Rect(0, 0, 9, 9),
                ViewboxUnits = BrushMappingMode.Absolute
            };
            brush.Freeze();
            _ventTile = brush;
            return brush;
        }

        public static BitmapSource GetKnurledRingBitmap(int size)
        {
            if (_knurledRing != null && _knurledRing.PixelWidth == size) return _knurledRing;

            var wb = new WriteableBitmap(size, size, 96, 96, PixelFormats.Bgra32, null);
            int stride = size * 4;
            byte[] pixels = new byte[size * stride];

            double cx = (size - 1) * 0.5;
            double cy = (size - 1) * 0.5;
            double outerR = size * 0.5 - 1.0;

            // Color stops within 1.8deg period matching Reference.html knurled ring
            // #fff 0..0.4, #999b95 0.49..0.99, #454641 1.14..1.42, #bfc0bb 1.5..1.8
            for (int y = 0; y < size; y++)
            {
                double dy = y - cy;
                int rowOff = y * stride;
                for (int x = 0; x < size; x++)
                {
                    double dx = x - cx;
                    double r = Math.Sqrt(dx * dx + dy * dy);
                    double alpha = Clamp01(outerR - r + 0.5);
                    if (alpha <= 0.0) continue;

                    double deg = Math.Atan2(dx, -dy) * 180.0 / Math.PI;
                    if (deg < 0.0) deg += 360.0;
                    double t = deg % 1.8;

                    double cr, cg, cb;
                    if (t < 0.40)
                    {
                        cr = 255.0; cg = 255.0; cb = 255.0;
                    }
                    else if (t < 0.49)
                    {
                        double k = (t - 0.40) / 0.09;
                        cr = Lerp(255.0, 153.0, k);
                        cg = Lerp(255.0, 155.0, k);
                        cb = Lerp(255.0, 149.0, k);
                    }
                    else if (t < 0.99)
                    {
                        cr = 153.0; cg = 155.0; cb = 149.0;
                    }
                    else if (t < 1.14)
                    {
                        double k = (t - 0.99) / 0.15;
                        cr = Lerp(153.0, 69.0, k);
                        cg = Lerp(155.0, 70.0, k);
                        cb = Lerp(149.0, 65.0, k);
                    }
                    else if (t < 1.42)
                    {
                        cr = 69.0; cg = 70.0; cb = 65.0;
                    }
                    else if (t < 1.50)
                    {
                        double k = (t - 1.42) / 0.08;
                        cr = Lerp(69.0, 191.0, k);
                        cg = Lerp(70.0, 192.0, k);
                        cb = Lerp(65.0, 187.0, k);
                    }
                    else
                    {
                        double k = (t - 1.50) / 0.30;
                        cr = Lerp(191.0, 255.0, k);
                        cg = Lerp(192.0, 255.0, k);
                        cb = Lerp(187.0, 255.0, k);
                    }

                    // 102deg ambient shading over knurling (top-left bright, lower-right shadow)
                    double proj = (dx * 0.978 + dy * 0.208) / outerR;
                    if (proj < -0.25)
                    {
                        double hi = Clamp01((-proj - 0.25) / 0.75) * 0.25;
                        cr = Lerp(cr, 255.0, hi);
                        cg = Lerp(cg, 255.0, hi);
                        cb = Lerp(cb, 255.0, hi);
                    }
                    else if (proj > 0.0 && proj < 0.70)
                    {
                        double sh = Math.Sin(proj / 0.70 * Math.PI) * 0.22;
                        cr *= (1.0 - sh);
                        cg *= (1.0 - sh);
                        cb *= (1.0 - sh);
                    }
                    else if (proj >= 0.70)
                    {
                        double rim = Clamp01((proj - 0.70) / 0.30) * 0.22;
                        cr = Lerp(cr, 255.0, rim);
                        cg = Lerp(cg, 255.0, rim);
                        cb = Lerp(cb, 255.0, rim);
                    }

                    byte a = (byte)Math.Round(alpha * 255.0);
                    int idx = rowOff + x * 4;
                    // Premultiplied BGRA32
                    double af = alpha;
                    pixels[idx + 0] = (byte)Math.Round(ClampByte(cb) * af);
                    pixels[idx + 1] = (byte)Math.Round(ClampByte(cg) * af);
                    pixels[idx + 2] = (byte)Math.Round(ClampByte(cr) * af);
                    pixels[idx + 3] = a;
                }
            }

            wb.WritePixels(new Int32Rect(0, 0, size, size), pixels, stride, 0);
            wb.Freeze();
            _knurledRing = wb;
            return wb;
        }

        public static BitmapSource GetAnisotropicFaceBitmap(int size)
        {
            if (_anisotropicFace != null && _anisotropicFace.PixelWidth == size) return _anisotropicFace;

            var wb = new WriteableBitmap(size, size, 96, 96, PixelFormats.Bgra32, null);
            int stride = size * 4;
            byte[] pixels = new byte[size * stride];

            double cx = (size - 1) * 0.5;
            double cy = (size - 1) * 0.5;
            double outerR = size * 0.5 - 1.0;

            double[] stops = new double[] { 0.00, 0.07, 0.14, 0.28, 0.41, 0.50, 0.62, 0.78, 0.88, 1.00 };
            byte[][] colors = new byte[][]
            {
                new byte[] { 0xBA, 0xBB, 0xB6 },
                new byte[] { 0xE2, 0xE3, 0xDF },
                new byte[] { 0xFD, 0xFE, 0xFB },
                new byte[] { 0xBD, 0xBE, 0xB9 },
                new byte[] { 0xE9, 0xE9, 0xE5 },
                new byte[] { 0xC2, 0xC3, 0xBE },
                new byte[] { 0xFB, 0xFB, 0xF9 },
                new byte[] { 0xC8, 0xCA, 0xC5 },
                new byte[] { 0xF9, 0xF9, 0xF8 },
                new byte[] { 0xBA, 0xBB, 0xB6 }
            };

            for (int y = 0; y < size; y++)
            {
                double dy = y - cy;
                int rowOff = y * stride;
                for (int x = 0; x < size; x++)
                {
                    double dx = x - cx;
                    double r = Math.Sqrt(dx * dx + dy * dy);
                    double alpha = Clamp01(outerR - r + 0.5);
                    if (alpha <= 0.0) continue;

                    double deg = Math.Atan2(dx, -dy) * 180.0 / Math.PI;
                    if (deg < 0.0) deg += 360.0;
                    // from 12deg
                    double frac = ((deg - 12.0 + 360.0) % 360.0) / 360.0;

                    int s = 0;
                    while (s < stops.Length - 2 && frac > stops[s + 1]) s++;
                    double seg = (stops[s + 1] - stops[s]);
                    double k = seg > 0.0 ? (frac - stops[s]) / seg : 0.0;

                    double cr = Lerp(colors[s][0], colors[s + 1][0], k);
                    double cg = Lerp(colors[s][1], colors[s + 1][1], k);
                    double cb = Lerp(colors[s][2], colors[s + 1][2], k);

                    // Ultra-subtle concentric lathe micro-grooves
                    double groove = Math.Sin(r * (Math.PI * 2.0 / 3.4));
                    double delta = groove * 3.8;
                    cr += delta;
                    cg += delta;
                    cb += delta;

                    // Crisp subtle rim bevel near edge
                    double edgeDist = outerR - r;
                    if (edgeDist < 2.2)
                    {
                        double rimShade = (1.0 - edgeDist / 2.2) * (dy < 0 ? 12.0 : -14.0);
                        cr += rimShade;
                        cg += rimShade;
                        cb += rimShade;
                    }

                    byte a = (byte)Math.Round(alpha * 255.0);
                    int idx = rowOff + x * 4;
                    pixels[idx + 0] = (byte)Math.Round(ClampByte(cb) * alpha);
                    pixels[idx + 1] = (byte)Math.Round(ClampByte(cg) * alpha);
                    pixels[idx + 2] = (byte)Math.Round(ClampByte(cr) * alpha);
                    pixels[idx + 3] = a;
                }
            }

            wb.WritePixels(new Int32Rect(0, 0, size, size), pixels, stride, 0);
            wb.Freeze();
            _anisotropicFace = wb;
            return wb;
        }

        private static double Clamp01(double v)
        {
            if (v < 0.0) return 0.0;
            if (v > 1.0) return 1.0;
            return v;
        }

        private static double ClampByte(double v)
        {
            if (v < 0.0) return 0.0;
            if (v > 255.0) return 255.0;
            return v;
        }

        private static double Lerp(double a, double b, double t)
        {
            return a + (b - a) * t;
        }
    }

    public class TitaniumKnobControl : Grid
    {
        public event Action<int> StepChanged;
        public event Action LockedInteractionAttempted;
        public event Action UnavailableInteractionAttempted;

        private readonly Canvas _canvas;
        private readonly Path[] _majorTicks = new Path[6];
        private readonly Button[] _stepButtons = new Button[6];
        private readonly RotateTransform _needleRotate;
        private readonly TextBlock _ratioText;
        private readonly TextBlock _pctText;
        private readonly FrameworkElement _knobHitTarget;

        private int _step = 15; // 10..15 -> 1.0x..1.5x
        private bool _isLocked;
        private bool _supportsCustomRatios = true;
        private bool _isFeatureAvailable = true;
        private bool _isDragging;
        private double? _lastDragAngle;

        public TitaniumKnobControl()
        {
            Width = double.NaN;
            Height = double.NaN;
            Focusable = true;
            FocusVisualStyle = null;
            Background = Brushes.Transparent;
            ToolTipService.SetShowOnDisabled(this, true);

            var vb = new Viewbox
            {
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            _canvas = new Canvas
            {
                Width = 400,
                Height = 400,
                Background = Brushes.Transparent
            };

            // 1. 61 Ticks from -120deg to +120deg (step 4deg), with 1px white engraved shadow underneath
            for (int k = 0; k <= 60; k++)
            {
                bool isMajor = (k % 12 == 0);
                bool isHalf = (k % 6 == 0);
                double yTop = isMajor ? 44.0 : (isHalf ? 51.0 : 55.0);
                double strokeW = isMajor ? 3.2 : (isHalf ? 2.1 : 1.3);
                double angle = k * 4.0 - 120.0;

                var geom = new LineGeometry(new Point(200, 65), new Point(200, yTop));
                var rtShadow = new RotateTransform(angle, 200, 200);
                var pShadow = new Path
                {
                    Data = geom,
                    Stroke = TitaniumPalette.Freeze(Color.FromArgb(0xDC, 0xFF, 0xFF, 0xFF)),
                    StrokeThickness = strokeW,
                    RenderTransform = rtShadow,
                    IsHitTestVisible = false
                };
                Canvas.SetTop(pShadow, 1.0);
                _canvas.Children.Add(pShadow);

                var p = new Path
                {
                    Data = geom,
                    Stroke = isMajor ? TitaniumPalette.Hex("#292A28") : TitaniumPalette.Hex("#565853"),
                    StrokeThickness = strokeW,
                    RenderTransform = new RotateTransform(angle, 200, 200),
                    IsHitTestVisible = false
                };
                _canvas.Children.Add(p);

                if (isMajor)
                {
                    _majorTicks[k / 12] = p;
                }
            }

            // 2. Knob ambient drop shadow & beveled bezel rings (center 200,200)
            var softShadow = new Ellipse
            {
                Width = 250,
                Height = 250,
                Fill = TitaniumPalette.Freeze(Color.FromArgb(0x28, 0x20, 0x21, 0x1C)),
                IsHitTestVisible = false,
                Effect = new BlurEffect { Radius = 24, RenderingBias = RenderingBias.Performance }
            };
            Canvas.SetLeft(softShadow, 81);
            Canvas.SetTop(softShadow, 96);
            _canvas.Children.Add(softShadow);

            var midShadow = new Ellipse
            {
                Width = 246,
                Height = 246,
                Fill = TitaniumPalette.Freeze(Color.FromArgb(0x52, 0x20, 0x21, 0x1C)),
                IsHitTestVisible = false,
                Effect = new BlurEffect { Radius = 12, RenderingBias = RenderingBias.Performance }
            };
            Canvas.SetLeft(midShadow, 80);
            Canvas.SetTop(midShadow, 89);
            _canvas.Children.Add(midShadow);

            // Outer bright recessed lip (#FFFFFFAE bottom highlight / #989A95 top shadow)
            var outerLip = new Ellipse
            {
                Width = 256,
                Height = 256,
                Stroke = TitaniumPalette.Grad("#989A95", "#FFFFFF", 0.5, 0.0, 0.5, 1.0),
                StrokeThickness = 2.0,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(outerLip, 72);
            Canvas.SetTop(outerLip, 72.5);
            _canvas.Children.Add(outerLip);

            // Middle bezel collar (#797C78 & #595A55)
            var midCollar = new Ellipse
            {
                Width = 252,
                Height = 252,
                Fill = TitaniumPalette.Hex("#595A55"),
                Stroke = TitaniumPalette.Hex("#797C78"),
                StrokeThickness = 1.5,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(midCollar, 74);
            Canvas.SetTop(midCollar, 74);
            _canvas.Children.Add(midCollar);

            // Inner dark seam ring (#191A17)
            var darkSeam = new Ellipse
            {
                Width = 246,
                Height = 246,
                Fill = TitaniumPalette.Hex("#191A17"),
                IsHitTestVisible = false
            };
            Canvas.SetLeft(darkSeam, 77);
            Canvas.SetTop(darkSeam, 77.5);
            _canvas.Children.Add(darkSeam);

            // 3. Knurled metal outer ring (diameter 244, centered at 200,200)
            var knurledImg = new Image
            {
                Width = 244,
                Height = 244,
                Source = TitaniumTextures.GetKnurledRingBitmap(512),
                IsHitTestVisible = false
            };
            RenderOptions.SetBitmapScalingMode(knurledImg, BitmapScalingMode.HighQuality);
            Canvas.SetLeft(knurledImg, 78);
            Canvas.SetTop(knurledImg, 78);
            _canvas.Children.Add(knurledImg);

            // 4. Anisotropic brushed metal face (diameter 224, centered at 200,200)
            var faceShadow = new Ellipse
            {
                Width = 224,
                Height = 224,
                Fill = TitaniumPalette.Freeze(Color.FromArgb(0x55, 0x33, 0x33, 0x33)),
                IsHitTestVisible = false,
                Effect = new BlurEffect { Radius = 4, RenderingBias = RenderingBias.Performance }
            };
            Canvas.SetLeft(faceShadow, 88);
            Canvas.SetTop(faceShadow, 90);
            _canvas.Children.Add(faceShadow);

            var faceImg = new Image
            {
                Width = 224,
                Height = 224,
                Source = TitaniumTextures.GetAnisotropicFaceBitmap(512),
                IsHitTestVisible = false
            };
            RenderOptions.SetBitmapScalingMode(faceImg, BitmapScalingMode.HighQuality);
            Canvas.SetLeft(faceImg, 88);
            Canvas.SetTop(faceImg, 88);
            _canvas.Children.Add(faceImg);

            var faceOutline = new Ellipse
            {
                Width = 224,
                Height = 224,
                Stroke = TitaniumPalette.Freeze(Color.FromArgb(0x66, 0x67, 0x6A, 0x64)),
                StrokeThickness = 1.0,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(faceOutline, 88);
            Canvas.SetTop(faceOutline, 88);
            _canvas.Children.Add(faceOutline);

            var faceHighlight = new Ellipse
            {
                Width = 222,
                Height = 222,
                Stroke = TitaniumPalette.Freeze(Color.FromArgb(0x99, 0xFF, 0xFF, 0xFF)),
                StrokeThickness = 1.0,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(faceHighlight, 89);
            Canvas.SetTop(faceHighlight, 89);
            _canvas.Children.Add(faceHighlight);

            // 5. Orange Needle Indicator (rotates around 200,200)
            _needleRotate = new RotateTransform(AngleForStep(_step), 112, 112);
            var needleHost = new Grid
            {
                Width = 224,
                Height = 224,
                IsHitTestVisible = false,
                RenderTransform = _needleRotate
            };
            var needleBorder = new Border
            {
                Width = 6.2,
                Height = 35,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                CornerRadius = new CornerRadius(1.2, 1.2, 3.2, 3.2),
                Background = TitaniumPalette.Grad("#FF6B28", "#F25614", 0, 0, 0, 1),
                BorderBrush = TitaniumPalette.Freeze(Color.FromArgb(0x55, 0x8A, 0x2C, 0x09)),
                BorderThickness = new Thickness(0.6),
                Effect = new DropShadowEffect
                {
                    Color = Colors.White,
                    Opacity = 0.85,
                    ShadowDepth = 1.2,
                    BlurRadius = 1.5,
                    Direction = 270
                }
            };
            needleHost.Children.Add(needleBorder);
            Canvas.SetLeft(needleHost, 88);
            Canvas.SetTop(needleHost, 88);
            _canvas.Children.Add(needleHost);

            // 6. Center upright readout (ratio + percentage)
            var centerStack = new StackPanel
            {
                Width = 200,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            _ratioText = new TextBlock
            {
                Text = "1.5×",
                FontFamily = new FontFamily("Arial, Segoe UI"),
                FontSize = 54,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.Ink,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(2, 6, 0, -4),
                Effect = new DropShadowEffect
                {
                    Color = Colors.White,
                    Opacity = 0.9,
                    ShadowDepth = 1.0,
                    BlurRadius = 0.5,
                    Direction = 270
                }
            };
            _pctText = new TextBlock
            {
                Text = "67%",
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontSize = 18.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.Hex("#4A4B48"),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 2, 0, 0),
                Effect = new DropShadowEffect
                {
                    Color = Colors.White,
                    Opacity = 0.9,
                    ShadowDepth = 1.0,
                    BlurRadius = 0.5,
                    Direction = 270
                }
            };
            centerStack.Children.Add(_ratioText);
            centerStack.Children.Add(_pctText);
            Canvas.SetLeft(centerStack, 100);
            Canvas.SetTop(centerStack, 148);
            _canvas.Children.Add(centerStack);

            // 7. Interactive Hit Area on Knob Face
            var hitCircle = new Ellipse
            {
                Width = 248,
                Height = 248,
                Fill = Brushes.Transparent,
                Cursor = Cursors.Hand
            };
            hitCircle.MouseLeftButtonDown += OnKnobMouseDown;
            hitCircle.MouseMove += OnKnobMouseMove;
            hitCircle.MouseLeftButtonUp += OnKnobMouseUp;
            hitCircle.LostMouseCapture += OnKnobLostCapture;
            hitCircle.MouseWheel += OnKnobMouseWheel;
            Canvas.SetLeft(hitCircle, 76);
            Canvas.SetTop(hitCircle, 76);
            _knobHitTarget = hitCircle;
            _canvas.Children.Add(hitCircle);

            // 8. Six clickable scale buttons around outer perimeter
            for (int i = 0; i < 6; i++)
            {
                int stepVal = 10 + i;
                double rad = (i * 48.0 - 120.0) * Math.PI / 180.0;
                double cx = 200.0 + 184.0 * Math.Sin(rad);
                double cy = 200.0 - 180.0 * Math.Cos(rad);

                var btn = CreateScaleLabelButton(string.Format("{0:0.0}", stepVal / 10.0), stepVal);
                Canvas.SetLeft(btn, cx - 23.0);
                Canvas.SetTop(btn, cy - 19.0);
                _canvas.Children.Add(btn);
                _stepButtons[i] = btn;
            }

            // 9. Engraved Bottom Label "渲染倍率"
            var labelShadow = new TextBlock
            {
                Text = "渲染倍率",
                Width = 140,
                TextAlignment = TextAlignment.Center,
                FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.Freeze(Color.FromArgb(0xB0, 0xFF, 0xFF, 0xFF)),
                IsHitTestVisible = false
            };
            Canvas.SetLeft(labelShadow, 130);
            Canvas.SetTop(labelShadow, 355);
            _canvas.Children.Add(labelShadow);

            var label = new TextBlock
            {
                Text = "渲染倍率",
                Width = 140,
                TextAlignment = TextAlignment.Center,
                FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.InkSoft,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(label, 130);
            Canvas.SetTop(label, 354);
            _canvas.Children.Add(label);

            vb.Child = _canvas;
            Children.Add(vb);

            KeyDown += OnControlKeyDown;
            UpdateVisuals(false, true);
        }

        public int Step
        {
            get { return _step; }
        }

        public float Ratio
        {
            get { return _step / 10.0f; }
        }

        public void SetStep(int step, bool animate, bool raiseEvent)
        {
            int clamped = ClampStep(step);
            bool changed = (clamped != _step);
            _step = clamped;
            UpdateVisuals(animate, false);
            if (changed && raiseEvent && StepChanged != null)
                StepChanged(_step);
        }

        public void SetStateFlags(bool isLocked, bool isFeatureAvailable, bool supportsCustomRatios)
        {
            _isLocked = isLocked;
            _isFeatureAvailable = isFeatureAvailable;
            _supportsCustomRatios = supportsCustomRatios;
            Opacity = isFeatureAvailable ? 1.0 : 0.48;
            if (_knobHitTarget != null)
                _knobHitTarget.Cursor = isFeatureAvailable ? (_isLocked ? Cursors.Arrow : Cursors.Hand) : Cursors.No;
            UpdateVisuals(false, true);
        }

        public int ComputeStepFromPointForTest(Point canvasPoint, double? previousAngle, out double? newLastAngle)
        {
            newLastAngle = previousAngle;
            double dx = canvasPoint.X - 200.0;
            double dy = canvasPoint.Y - 200.0;
            if (Math.Sqrt(dx * dx + dy * dy) < 36.0)
                return _step;

            double deg = Math.Atan2(dx, -dy) * 180.0 / Math.PI;
            if (previousAngle.HasValue && Math.Abs(deg - previousAngle.Value) > 180.0)
                return _step;

            newLastAngle = deg;
            if (Math.Abs(deg) > 150.0)
                return _step;

            return ClampToAllowed(10 + (int)Math.Round((deg + 120.0) / 48.0));
        }

        private int ClampToAllowed(int candidate)
        {
            int c = ClampStep(candidate);
            if (_supportsCustomRatios) return c;
            // Only 1.0x (10) and 1.5x (15) allowed
            return (c <= 12) ? 10 : 15;
        }

        private static int ClampStep(int v)
        {
            if (v < 10) return 10;
            if (v > 15) return 15;
            return v;
        }

        private static double AngleForStep(int step)
        {
            return (step - 10) * 48.0 - 120.0;
        }

        private Button CreateScaleLabelButton(string text, int stepVal)
        {
            var btn = new Button
            {
                Width = 46,
                Height = 38,
                Content = text,
                Tag = stepVal,
                Cursor = Cursors.Hand,
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontSize = 16.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.Ink,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Focusable = true
            };
            System.Windows.Automation.AutomationProperties.SetName(btn, text + " 倍");

            var tpl = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            var g = new FrameworkElementFactory(typeof(Grid));

            var sh = new FrameworkElementFactory(typeof(TextBlock));
            sh.SetValue(TextBlock.TextProperty, text);
            sh.SetValue(TextBlock.ForegroundProperty, TitaniumPalette.Freeze(Color.FromArgb(0xB8, 0xFF, 0xFF, 0xFF)));
            sh.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            sh.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            sh.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 1.2, 0, 0));

            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);

            g.AppendChild(sh);
            g.AppendChild(cp);
            bd.AppendChild(g);
            tpl.VisualTree = bd;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Control.ForegroundProperty, TitaniumPalette.PopOrangeHover));
            tpl.Triggers.Add(hover);

            btn.Template = tpl;
            btn.Click += (s, e) =>
            {
                Focus();
                if (!_isFeatureAvailable)
                {
                    if (UnavailableInteractionAttempted != null) UnavailableInteractionAttempted();
                    return;
                }
                if (_isLocked)
                {
                    if (LockedInteractionAttempted != null) LockedInteractionAttempted();
                    return;
                }
                int target = ClampToAllowed(stepVal);
                SetStep(target, true, true);
            };
            return btn;
        }

        private void OnKnobMouseDown(object sender, MouseButtonEventArgs e)
        {
            Focus();
            if (!_isFeatureAvailable)
            {
                if (UnavailableInteractionAttempted != null) UnavailableInteractionAttempted();
                e.Handled = true;
                return;
            }
            if (_isLocked)
            {
                if (LockedInteractionAttempted != null) LockedInteractionAttempted();
                e.Handled = true;
                return;
            }
            _isDragging = true;
            _lastDragAngle = null;
            _knobHitTarget.CaptureMouse();
            _knobHitTarget.Cursor = Cursors.Hand;
            HandleDragPoint(e.GetPosition(_canvas));
            e.Handled = true;
        }

        private void OnKnobMouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDragging || !_knobHitTarget.IsMouseCaptured) return;
            HandleDragPoint(e.GetPosition(_canvas));
        }

        private void OnKnobMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_isDragging)
            {
                _isDragging = false;
                _lastDragAngle = null;
                if (_knobHitTarget.IsMouseCaptured) _knobHitTarget.ReleaseMouseCapture();
            }
        }

        private void OnKnobLostCapture(object sender, MouseEventArgs e)
        {
            _isDragging = false;
            _lastDragAngle = null;
        }

        private void HandleDragPoint(Point p)
        {
            double? nextLast;
            int nextStep = ComputeStepFromPointForTest(p, _lastDragAngle, out nextLast);
            _lastDragAngle = nextLast;
            if (nextStep != _step)
            {
                SetStep(nextStep, true, true);
            }
        }

        private void OnKnobMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (!_isFeatureAvailable) return;
            if (_isLocked)
            {
                if (LockedInteractionAttempted != null) LockedInteractionAttempted();
                e.Handled = true;
                return;
            }
            int dir = e.Delta > 0 ? 1 : -1;
            StepByDelta(dir);
            e.Handled = true;
        }

        private void OnControlKeyDown(object sender, KeyEventArgs e)
        {
            int dir = 0;
            if (e.Key == Key.Right || e.Key == Key.Up) dir = 1;
            else if (e.Key == Key.Left || e.Key == Key.Down) dir = -1;
            if (dir == 0) return;

            e.Handled = true;
            if (!_isFeatureAvailable) return;
            if (_isLocked)
            {
                if (LockedInteractionAttempted != null) LockedInteractionAttempted();
                return;
            }
            StepByDelta(dir);
        }

        private void StepByDelta(int dir)
        {
            int target;
            if (_supportsCustomRatios)
            {
                target = ClampStep(_step + dir);
            }
            else
            {
                target = (dir > 0) ? 15 : 10;
            }
            SetStep(target, true, true);
        }

        private void UpdateVisuals(bool animate, bool immediate)
        {
            double ratio = _step / 10.0;
            int pct = (int)Math.Round(100.0 / ratio);
            _ratioText.Text = string.Format("{0:0.0}×", ratio);
            _pctText.Text = string.Format("{0}%", pct);
            System.Windows.Automation.AutomationProperties.SetName(this, string.Format("渲染倍率 {0:0.0} 倍", ratio));

            double targetAngle = AngleForStep(_step);
            if (!animate || immediate || !SystemParameters.ClientAreaAnimation)
            {
                _needleRotate.BeginAnimation(RotateTransform.AngleProperty, null);
                _needleRotate.Angle = targetAngle;
            }
            else
            {
                var anim = new DoubleAnimation
                {
                    To = targetAngle,
                    Duration = TimeSpan.FromMilliseconds(_isDragging ? 85 : 210),
                    EasingFunction = _isDragging
                        ? (IEasingFunction)new QuadraticEase { EasingMode = EasingMode.EaseOut }
                        : new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.22 }
                };
                _needleRotate.BeginAnimation(RotateTransform.AngleProperty, anim, HandoffBehavior.SnapshotAndReplace);
            }

            int activeIdx = _step - 10;
            for (int i = 0; i < 6; i++)
            {
                bool isLit = (i == activeIdx);
                bool isAllowed = _supportsCustomRatios || i == 0 || i == 5;
                if (_majorTicks[i] != null)
                {
                    _majorTicks[i].Stroke = isLit
                        ? TitaniumPalette.PopOrange
                        : (isAllowed ? TitaniumPalette.Hex("#292A28") : TitaniumPalette.Hex("#9EA09C"));
                }
                if (_stepButtons[i] != null)
                {
                    _stepButtons[i].IsEnabled = !_isFeatureAvailable || isAllowed;
                    _stepButtons[i].Cursor = !_isFeatureAvailable ? Cursors.Help : Cursors.Hand;
                    _stepButtons[i].Foreground = isLit
                        ? TitaniumPalette.PopOrangeDark
                        : (isAllowed ? TitaniumPalette.Ink : TitaniumPalette.Hex("#9A9C97"));
                    _stepButtons[i].Opacity = isAllowed ? 1.0 : 0.45;
                }
            }
        }
    }

    public static class TitaniumUiFactory
    {
        public static FrameworkElement CreateBrandLogo(double width, double height)
        {
            var vb = new Viewbox { Width = width, Height = height, Stretch = Stretch.Uniform };
            var c = new Canvas { Width = 28, Height = 28 };

            var whiteDrop = new DropShadowEffect
            {
                Color = Colors.White,
                Opacity = 0.85,
                ShadowDepth = 1.0,
                BlurRadius = 0.4,
                Direction = 270
            };

            // Upper chevron prism (matches classic NovaFSR v1.4.3 / app.ico silhouette)
            var chevron = new Polygon
            {
                Points = new PointCollection(new[]
                {
                    new Point(14, 3.2),
                    new Point(23.6, 14.8),
                    new Point(19.3, 14.8),
                    new Point(14, 8.6),
                    new Point(8.7, 14.8),
                    new Point(4.4, 14.8)
                }),
                Fill = TitaniumPalette.Grad("#2E302D", "#1C1D1B", 0, 0, 1, 1),
                Effect = whiteDrop
            };

            // Lower diamond core spark (matches classic NovaFSR silhouette, tuned to industrial orange)
            var spark = new Polygon
            {
                Points = new PointCollection(new[]
                {
                    new Point(14, 12.8),
                    new Point(18.6, 18.2),
                    new Point(14, 23.6),
                    new Point(9.4, 18.2)
                }),
                Fill = TitaniumPalette.Grad("#FF7633", "#F05212", 0, 0, 1, 1),
                Effect = whiteDrop
            };

            c.Children.Add(chevron);
            c.Children.Add(spark);
            vb.Child = c;
            return vb;
        }

        public static FrameworkElement CreateFlowArrows(double width)
        {
            var vb = new Viewbox { Width = width, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center };
            var c = new Canvas { Width = 42, Height = 18 };
            double[] ops = new double[] { 0.28, 0.50, 0.80, 1.00 };
            double[] xs = new double[] { 3, 13, 23, 33 };
            for (int i = 0; i < 4; i++)
            {
                c.Children.Add(new Path
                {
                    Data = Geometry.Parse(string.Format("M{0},3 L{1},9 L{0},15", xs[i], xs[i] + 6)),
                    Stroke = TitaniumPalette.LcdAmber,
                    StrokeThickness = 2.2,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    StrokeLineJoin = PenLineJoin.Round,
                    Opacity = ops[i]
                });
            }
            vb.Child = c;
            return vb;
        }

        public static FrameworkElement CreateVectorIcon(string pathData, double size, Brush stroke, double thickness)
        {
            var vb = new Viewbox { Width = size, Height = size, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center };
            var c = new Canvas { Width = 24, Height = 24 };
            c.Children.Add(new Path
            {
                Data = Geometry.Parse(pathData),
                Stroke = stroke,
                StrokeThickness = thickness,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round
            });
            vb.Child = c;
            return vb;
        }

        public static Button CreateWindowKeyButton(string iconPath, bool isClose, string tooltip)
        {
            var btn = new Button
            {
                Width = 51,
                Height = 36,
                Cursor = Cursors.Hand,
                ToolTip = tooltip,
                Background = TitaniumPalette.KeycapBrush(),
                Foreground = TitaniumPalette.Hex("#2F302E")
            };
            System.Windows.Automation.AutomationProperties.SetName(btn, tooltip);

            var icon = CreateVectorIcon(iconPath, 18, TitaniumPalette.Hex("#2F302E"), 1.9);
            var vbIcon = icon as Viewbox;
            var iconCanvas = vbIcon != null ? vbIcon.Child as Canvas : null;
            var iconPathEl = iconCanvas != null && iconCanvas.Children.Count > 0 ? iconCanvas.Children[0] as Path : null;
            if (iconPathEl != null)
            {
                iconPathEl.SetBinding(Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground")
                {
                    Source = btn
                });
            }
            btn.Content = icon;

            var tpl = new ControlTemplate(typeof(Button));
            var outer = new FrameworkElementFactory(typeof(Grid));
            var drop = new FrameworkElementFactory(typeof(Border));
            drop.Name = "drop";
            drop.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            drop.SetValue(Border.BackgroundProperty, isClose ? TitaniumPalette.Hex("#757772") : TitaniumPalette.Hex("#757772"));
            drop.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 2, 0, 0));

            var cap = new FrameworkElementFactory(typeof(Border));
            cap.Name = "cap";
            cap.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            cap.SetValue(Border.BackgroundProperty, TitaniumPalette.KeycapBrush());
            cap.SetValue(Border.BorderBrushProperty, TitaniumPalette.Freeze(Color.FromArgb(0xE0, 0xFF, 0xFF, 0xFF)));
            cap.SetValue(Border.BorderThicknessProperty, new Thickness(0, 1, 0, 0));
            cap.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 2));

            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            cap.AppendChild(cp);

            outer.AppendChild(drop);
            outer.AppendChild(cap);
            tpl.VisualTree = outer;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            if (isClose)
            {
                hover.Setters.Add(new Setter(Border.BackgroundProperty, TitaniumPalette.Grad("#F66A42", "#D9411A", 0, 0, 0, 1), "cap"));
                hover.Setters.Add(new Setter(Border.BackgroundProperty, TitaniumPalette.Hex("#A13313"), "drop"));
                hover.Setters.Add(new Setter(Border.BorderBrushProperty, TitaniumPalette.Hex("#FFC6A9"), "cap"));
                hover.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
            }
            else
            {
                hover.Setters.Add(new Setter(Border.BackgroundProperty, TitaniumPalette.KeycapHoverBrush(), "cap"));
            }
            tpl.Triggers.Add(hover);

            var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, 2, 0, 0), "cap"));
            tpl.Triggers.Add(pressed);

            btn.Template = tpl;
            return btn;
        }

        public static Button CreateMechanicalSilverButton(object content, double minWidth, double height, double cornerRadius, double fontSize)
        {
            var btn = new Button
            {
                Content = content,
                MinWidth = minWidth,
                Height = height,
                Cursor = Cursors.Hand,
                FontSize = fontSize,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.Ink,
                Background = TitaniumPalette.KeycapBrush()
            };

            var tpl = new ControlTemplate(typeof(Button));
            var outer = new FrameworkElementFactory(typeof(Grid));
            outer.Name = "root";

            var baseWhite = new FrameworkElementFactory(typeof(Border));
            baseWhite.SetValue(Border.CornerRadiusProperty, new CornerRadius(cornerRadius));
            baseWhite.SetValue(Border.BackgroundProperty, TitaniumPalette.Freeze(Color.FromArgb(0x99, 0xFF, 0xFF, 0xFF)));
            baseWhite.SetValue(FrameworkElement.MarginProperty, new Thickness(-0.5, 4, -0.5, 0));

            var baseRim = new FrameworkElementFactory(typeof(Border));
            baseRim.Name = "baseRim";
            baseRim.SetValue(Border.CornerRadiusProperty, new CornerRadius(cornerRadius));
            baseRim.SetValue(Border.BackgroundProperty, TitaniumPalette.Hex("#797A76"));
            baseRim.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 3, 0, 1));

            var midRim = new FrameworkElementFactory(typeof(Border));
            midRim.Name = "midRim";
            midRim.SetValue(Border.CornerRadiusProperty, new CornerRadius(cornerRadius));
            midRim.SetValue(Border.BackgroundProperty, TitaniumPalette.Hex("#A9AAA6"));
            midRim.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 2, 0, 2));

            var cap = new FrameworkElementFactory(typeof(Border));
            cap.Name = "cap";
            cap.SetValue(Border.CornerRadiusProperty, new CornerRadius(cornerRadius));
            cap.SetValue(Border.BackgroundProperty, TitaniumPalette.KeycapBrush());
            cap.SetValue(Border.BorderBrushProperty, TitaniumPalette.Hex("#92938E"));
            cap.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            cap.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 4));
            cap.SetValue(Border.PaddingProperty, new Thickness(14, 0, 14, 0));

            // Vertical divider / top specular rim inside silver keycap
            var innerHi = new FrameworkElementFactory(typeof(Border));
            innerHi.SetValue(Border.CornerRadiusProperty, new CornerRadius(Math.Max(1.0, cornerRadius - 1.0)));
            innerHi.SetValue(Border.BorderBrushProperty, TitaniumPalette.Freeze(Color.FromArgb(0xC8, 0xFF, 0xFF, 0xFF)));
            innerHi.SetValue(Border.BorderThicknessProperty, new Thickness(0, 1, 0, 0));
            innerHi.SetValue(FrameworkElement.MarginProperty, new Thickness(-14, 0, -14, 0));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            cp.SetValue(FrameworkElement.MarginProperty, new Thickness(14, 0, 14, 0));
            innerHi.AppendChild(cp);
            cap.AppendChild(innerHi);

            outer.AppendChild(baseWhite);
            outer.AppendChild(baseRim);
            outer.AppendChild(midRim);
            outer.AppendChild(cap);
            tpl.VisualTree = outer;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, TitaniumPalette.KeycapHoverBrush(), "cap"));
            tpl.Triggers.Add(hover);

            var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, 3, 0, 1), "cap"));
            pressed.Setters.Add(new Setter(Border.BackgroundProperty, TitaniumPalette.KeycapPressedBrush(), "cap"));
            tpl.Triggers.Add(pressed);

            var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45, "root"));
            tpl.Triggers.Add(disabled);

            btn.Template = tpl;
            return btn;
        }

        public static Button CreateRecessedHeaderChip(string text, string tooltip)
        {
            var btn = new Button
            {
                Content = text,
                Height = 28,
                Cursor = Cursors.Hand,
                FontFamily = new FontFamily("Cascadia Mono, Consolas, Microsoft YaHei UI"),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.Hex("#555653"),
                ToolTip = tooltip,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(9, 0, 9, 0)
            };
            System.Windows.Automation.AutomationProperties.SetName(btn, tooltip);

            var tpl = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "bd";
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
            bd.SetValue(Border.BackgroundProperty, TitaniumPalette.Freeze(Color.FromArgb(0x18, 0x85, 0x87, 0x84)));
            bd.SetValue(Border.BorderBrushProperty, TitaniumPalette.Freeze(Color.FromArgb(0x45, 0x27, 0x2B, 0x28)));
            bd.SetValue(Border.BorderThicknessProperty, new Thickness(0, 1, 0, 0));
            bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));

            var bot = new FrameworkElementFactory(typeof(Border));
            bot.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
            bot.SetValue(Border.BorderBrushProperty, TitaniumPalette.Freeze(Color.FromArgb(0xE0, 0xFF, 0xFF, 0xFF)));
            bot.SetValue(Border.BorderThicknessProperty, new Thickness(0, 0, 0, 1));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bot.AppendChild(cp);
            bd.AppendChild(bot);
            tpl.VisualTree = bd;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, TitaniumPalette.Freeze(Color.FromArgb(0x2A, 0x6A, 0x6C, 0x68)), "bd"));
            hover.Setters.Add(new Setter(Control.ForegroundProperty, TitaniumPalette.Ink));
            tpl.Triggers.Add(hover);

            var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(Border.BackgroundProperty, TitaniumPalette.Freeze(Color.FromArgb(0x36, 0x45, 0x47, 0x44)), "bd"));
            tpl.Triggers.Add(pressed);

            btn.Template = tpl;
            return btn;
        }

        public static Button CreateOrangePowerButton(double minWidth, double height, out TextBlock labelBlock)
        {
            var btn = new Button
            {
                MinWidth = minWidth,
                Height = height,
                Cursor = Cursors.Hand,
                Foreground = TitaniumPalette.PowerText,
                FontSize = 16,
                FontWeight = FontWeights.SemiBold
            };

            var content = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var icon = CreateVectorIcon("M12,2 L12,12 M5.55,5.6 A9,9 0 1 0 18.45,5.6", 18, TitaniumPalette.PowerText, 2.35);
            icon.Margin = new Thickness(0, 0, 11, 0);
            labelBlock = new TextBlock
            {
                Text = "启用 Exact 加速",
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.PowerText,
                VerticalAlignment = VerticalAlignment.Center
            };
            content.Children.Add(icon);
            content.Children.Add(labelBlock);
            btn.Content = content;

            var tpl = new ControlTemplate(typeof(Button));
            var outer = new FrameworkElementFactory(typeof(Grid));
            outer.Name = "root";

            var bottomWhite = new FrameworkElementFactory(typeof(Border));
            bottomWhite.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            bottomWhite.SetValue(Border.BackgroundProperty, TitaniumPalette.Freeze(Color.FromArgb(0x90, 0xFF, 0xFF, 0xFF)));
            bottomWhite.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 5, 0, 0));

            var rimDark = new FrameworkElementFactory(typeof(Border));
            rimDark.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            rimDark.SetValue(Border.BackgroundProperty, TitaniumPalette.Hex("#953611"));
            rimDark.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 4, 0, 1));

            var rimMid = new FrameworkElementFactory(typeof(Border));
            rimMid.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            rimMid.SetValue(Border.BackgroundProperty, TitaniumPalette.Hex("#BC4713"));
            rimMid.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 2, 0, 3));

            var cap = new FrameworkElementFactory(typeof(Border));
            cap.Name = "cap";
            cap.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            cap.SetValue(Border.BackgroundProperty, TitaniumPalette.OrangeRunBrush());
            cap.SetValue(Border.BorderBrushProperty, TitaniumPalette.Hex("#A64617"));
            cap.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            cap.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 4));
            cap.SetValue(Border.PaddingProperty, new Thickness(20, 0, 20, 0));

            var topShine = new FrameworkElementFactory(typeof(Border));
            topShine.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            topShine.SetValue(Border.BorderBrushProperty, TitaniumPalette.Freeze(Color.FromArgb(0xB8, 0xFF, 0xCE, 0x9D)));
            topShine.SetValue(Border.BorderThicknessProperty, new Thickness(0, 1, 0, 0));
            topShine.SetValue(FrameworkElement.MarginProperty, new Thickness(-20, 0, -20, 0));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            cp.SetValue(FrameworkElement.MarginProperty, new Thickness(20, 0, 20, 0));
            topShine.AppendChild(cp);
            cap.AppendChild(topShine);

            outer.AppendChild(bottomWhite);
            outer.AppendChild(rimDark);
            outer.AppendChild(rimMid);
            outer.AppendChild(cap);
            tpl.VisualTree = outer;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, TitaniumPalette.OrangeRunHoverBrush(), "cap"));
            tpl.Triggers.Add(hover);

            var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, 4, 0, 0), "cap"));
            tpl.Triggers.Add(pressed);

            var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45, "root"));
            tpl.Triggers.Add(disabled);

            btn.Template = tpl;
            return btn;
        }

        public static Button CreateModelKeyButton(string label, out Border ledBar, out TextBlock titleTb)
        {
            var btn = new Button
            {
                Height = 64,
                Cursor = Cursors.Hand,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            ToolTipService.SetShowOnDisabled(btn, true);
            System.Windows.Automation.AutomationProperties.SetName(btn, label);

            var stack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            ledBar = new Border
            {
                Width = 22,
                Height = 4,
                CornerRadius = new CornerRadius(2),
                Background = TitaniumPalette.Hex("#AAABA5"),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 7)
            };
            titleTb = new TextBlock
            {
                Text = label,
                FontSize = 15.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.Ink,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            stack.Children.Add(ledBar);
            stack.Children.Add(titleTb);
            btn.Content = stack;

            var tpl = new ControlTemplate(typeof(Button));
            var root = new FrameworkElementFactory(typeof(Grid));
            root.Name = "root";

            var baseWhite = new FrameworkElementFactory(typeof(Border));
            baseWhite.Name = "baseWhite";
            baseWhite.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            baseWhite.SetValue(Border.BackgroundProperty, TitaniumPalette.Freeze(Color.FromArgb(0xB0, 0xFF, 0xFF, 0xFF)));
            baseWhite.SetValue(FrameworkElement.MarginProperty, new Thickness(-0.5, 4, -0.5, 0));

            var baseRim = new FrameworkElementFactory(typeof(Border));
            baseRim.Name = "baseRim";
            baseRim.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            baseRim.SetValue(Border.BackgroundProperty, TitaniumPalette.Hex("#797A76"));
            baseRim.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 3, 0, 1));

            var midRim = new FrameworkElementFactory(typeof(Border));
            midRim.Name = "midRim";
            midRim.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            midRim.SetValue(Border.BackgroundProperty, TitaniumPalette.Hex("#A9AAA6"));
            midRim.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 2, 0, 2));

            var cap = new FrameworkElementFactory(typeof(Border));
            cap.Name = "cap";
            cap.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            cap.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            cap.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            cap.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            cap.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 4));

            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            cap.AppendChild(cp);

            root.AppendChild(baseWhite);
            root.AppendChild(baseRim);
            root.AppendChild(midRim);
            root.AppendChild(cap);
            tpl.VisualTree = root;

            var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.42, "root"));
            tpl.Triggers.Add(disabled);

            var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, 3, 0, 1), "cap"));
            tpl.Triggers.Add(pressed);

            btn.Template = tpl;
            ApplyModelKeyVisual(btn, ledBar, titleTb, false);
            return btn;
        }

        public static void ApplyModelKeyVisual(Button btn, Border ledBar, TextBlock titleTb, bool isSelected, bool isAvailable = true)
        {
            if (!isAvailable)
            {
                btn.Background = TitaniumPalette.KeycapBrush();
                btn.BorderBrush = TitaniumPalette.Hex("#A4A6A0");
                btn.Margin = new Thickness(0);
                btn.RenderTransform = null;
                btn.Opacity = 0.48;
                btn.Cursor = Cursors.Help;
                ledBar.Background = TitaniumPalette.Hex("#B8B9B3");
                ledBar.Effect = null;
                titleTb.Foreground = TitaniumPalette.Hex("#6A6C67");
                return;
            }

            btn.Opacity = 1.0;
            btn.Cursor = Cursors.Hand;
            if (isSelected)
            {
                btn.Background = TitaniumPalette.Grad("#30312F", "#41423E", 0, 0, 0, 1);
                btn.BorderBrush = TitaniumPalette.Hex("#1F201E");
                btn.Margin = new Thickness(0);
                btn.RenderTransform = new TranslateTransform(0, 2.5);
                ledBar.Background = TitaniumPalette.Hex("#FF7B3D");
                ledBar.Effect = new DropShadowEffect
                {
                    Color = Color.FromRgb(0xF5, 0x5B, 0x19),
                    Opacity = 0.95,
                    ShadowDepth = 0,
                    BlurRadius = 9
                };
                titleTb.Foreground = Brushes.White;
            }
            else
            {
                btn.Background = TitaniumPalette.KeycapBrush();
                btn.BorderBrush = TitaniumPalette.Hex("#92938E");
                btn.Margin = new Thickness(0);
                btn.RenderTransform = null;
                ledBar.Background = TitaniumPalette.Hex("#AAABA5");
                ledBar.Effect = null;
                titleTb.Foreground = TitaniumPalette.Ink;
            }
        }

        public static Button CreateGhostLinkButton(string text, string iconPath)
        {
            var btn = new Button
            {
                Cursor = Cursors.Hand,
                Height = 36,
                Padding = new Thickness(6, 0, 6, 0),
                Foreground = TitaniumPalette.Hex("#42433F"),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0)
            };
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (!string.IsNullOrEmpty(iconPath))
            {
                var ic = CreateVectorIcon(iconPath, 16, TitaniumPalette.Hex("#42433F"), 1.7);
                ic.Margin = new Thickness(0, 0, 6, 0);
                sp.Children.Add(ic);
            }
            sp.Children.Add(new TextBlock
            {
                Text = text,
                FontSize = 13,
                FontWeight = FontWeights.Medium,
                Foreground = TitaniumPalette.Hex("#42433F"),
                VerticalAlignment = VerticalAlignment.Center
            });
            btn.Content = sp;

            var tpl = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "bd";
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, TitaniumPalette.Freeze(Color.FromArgb(0x16, 0x22, 0x23, 0x20)), "bd"));
            tpl.Triggers.Add(hover);

            btn.Template = tpl;
            return btn;
        }

        public static CheckBox CreateOrangeCheckBox(bool isChecked)
        {
            var cb = new CheckBox
            {
                IsChecked = isChecked,
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                Width = 22,
                Height = 22
            };

            var tpl = new ControlTemplate(typeof(CheckBox));
            var box = new FrameworkElementFactory(typeof(Border));
            box.Name = "box";
            box.SetValue(Border.WidthProperty, 20.0);
            box.SetValue(Border.HeightProperty, 20.0);
            box.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            box.SetValue(Border.BackgroundProperty, TitaniumPalette.Hex("#F3F3EF"));
            box.SetValue(Border.BorderBrushProperty, TitaniumPalette.Hex("#9A9B96"));
            box.SetValue(Border.BorderThicknessProperty, new Thickness(1.2));

            var check = new FrameworkElementFactory(typeof(Path));
            check.Name = "chk";
            check.SetValue(Path.DataProperty, Geometry.Parse("M4,10 L8,14 L15.5,5.5"));
            check.SetValue(Path.StrokeProperty, Brushes.White);
            check.SetValue(Path.StrokeThicknessProperty, 2.3);
            check.SetValue(Path.StrokeStartLineCapProperty, PenLineCap.Round);
            check.SetValue(Path.StrokeEndLineCapProperty, PenLineCap.Round);
            check.SetValue(Path.StrokeLineJoinProperty, PenLineJoin.Round);
            check.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);
            box.AppendChild(check);
            tpl.VisualTree = box;

            var checkedTrigger = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
            checkedTrigger.Setters.Add(new Setter(Border.BackgroundProperty, TitaniumPalette.PopOrange, "box"));
            checkedTrigger.Setters.Add(new Setter(Border.BorderBrushProperty, TitaniumPalette.Hex("#C7430B"), "box"));
            checkedTrigger.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "chk"));
            tpl.Triggers.Add(checkedTrigger);

            cb.Template = tpl;
            return cb;
        }

        public static ComboBox CreateLightSilverComboBox()
        {
            var cb = new ComboBox
            {
                FontSize = 12,
                Height = 32,
                Foreground = TitaniumPalette.Ink,
                Background = TitaniumPalette.Hex("#F7F7F4"),
                BorderBrush = TitaniumPalette.Hex("#A5A7A2"),
                DisplayMemberPath = "ComboLabel"
            };

            var tpl = new ControlTemplate(typeof(ComboBox));
            var rootGrid = new FrameworkElementFactory(typeof(Grid));

            var toggle = new FrameworkElementFactory(typeof(ToggleButton));
            toggle.Name = "ToggleButton";
            toggle.SetValue(ToggleButton.FocusableProperty, false);
            toggle.SetValue(ToggleButton.ClickModeProperty, ClickMode.Press);
            toggle.SetBinding(ToggleButton.IsCheckedProperty, new System.Windows.Data.Binding("IsDropDownOpen")
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent),
                Mode = System.Windows.Data.BindingMode.TwoWay
            });

            var toggleTpl = new ControlTemplate(typeof(ToggleButton));
            var tBd = new FrameworkElementFactory(typeof(Border));
            tBd.SetValue(Border.BackgroundProperty, TitaniumPalette.Hex("#F7F7F4"));
            tBd.SetValue(Border.BorderBrushProperty, TitaniumPalette.Hex("#A5A7A2"));
            tBd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            tBd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            var arrow = new FrameworkElementFactory(typeof(TextBlock));
            arrow.SetValue(TextBlock.TextProperty, "▾");
            arrow.SetValue(TextBlock.ForegroundProperty, TitaniumPalette.Muted);
            arrow.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
            arrow.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            arrow.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 10, 0));
            tBd.AppendChild(arrow);
            toggleTpl.VisualTree = tBd;
            toggle.SetValue(Control.TemplateProperty, toggleTpl);
            rootGrid.AppendChild(toggle);

            var contentSite = new FrameworkElementFactory(typeof(ContentPresenter));
            contentSite.SetValue(UIElement.IsHitTestVisibleProperty, false);
            contentSite.SetBinding(ContentPresenter.ContentProperty, new System.Windows.Data.Binding("SelectionBoxItem")
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
            });
            contentSite.SetValue(TextBlock.ForegroundProperty, TitaniumPalette.Ink);
            contentSite.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            contentSite.SetValue(FrameworkElement.MarginProperty, new Thickness(10, 0, 26, 0));
            contentSite.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            rootGrid.AppendChild(contentSite);

            var popup = new FrameworkElementFactory(typeof(Popup));
            popup.Name = "Popup";
            popup.SetValue(Popup.PlacementProperty, PlacementMode.Bottom);
            popup.SetValue(Popup.AllowsTransparencyProperty, true);
            popup.SetValue(Popup.FocusableProperty, false);
            popup.SetValue(Popup.PopupAnimationProperty, PopupAnimation.Fade);
            popup.SetBinding(Popup.IsOpenProperty, new System.Windows.Data.Binding("IsDropDownOpen")
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
            });

            var dropBorder = new FrameworkElementFactory(typeof(Border));
            dropBorder.SetValue(Border.BackgroundProperty, TitaniumPalette.Hex("#F5F5F2"));
            dropBorder.SetValue(Border.BorderBrushProperty, TitaniumPalette.Hex("#A5A7A2"));
            dropBorder.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            dropBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            dropBorder.SetBinding(FrameworkElement.MinWidthProperty, new System.Windows.Data.Binding("ActualWidth")
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
            });
            var sv = new FrameworkElementFactory(typeof(ScrollViewer));
            var itemsPresenter = new FrameworkElementFactory(typeof(ItemsPresenter));
            sv.AppendChild(itemsPresenter);
            dropBorder.AppendChild(sv);
            popup.AppendChild(dropBorder);
            rootGrid.AppendChild(popup);

            tpl.VisualTree = rootGrid;
            cb.Template = tpl;

            var itemStyle = new Style(typeof(ComboBoxItem));
            itemStyle.Setters.Add(new Setter(ComboBoxItem.ForegroundProperty, TitaniumPalette.Ink));
            itemStyle.Setters.Add(new Setter(ComboBoxItem.BackgroundProperty, Brushes.Transparent));
            itemStyle.Setters.Add(new Setter(ComboBoxItem.PaddingProperty, new Thickness(10, 7, 10, 7)));
            var hoverT = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hoverT.Setters.Add(new Setter(ComboBoxItem.BackgroundProperty, TitaniumPalette.Hex("#E3E4DF")));
            itemStyle.Triggers.Add(hoverT);
            cb.ItemContainerStyle = itemStyle;

            return cb;
        }
    }
}
