using System.Drawing.Drawing2D;

namespace EoloPrinter
{
    /// <summary>Indicador de actividad: un arco que gira mientras <see cref="Spinning"/> está activo.</summary>
    public class Spinner : Control
    {
        private readonly System.Windows.Forms.Timer _timer = new() { Interval = 30 };
        private int _angle;

        public Spinner()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            Size = new Size(20, 20);
            ForeColor = Color.FromArgb(36, 101, 223);
            _timer.Tick += (_, _) =>
            {
                _angle = (_angle + 12) % 360;
                Invalidate();
            };
        }

        public bool Spinning
        {
            get => _timer.Enabled;
            set
            {
                _timer.Enabled = value;
                Visible = value;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            float grosor = Math.Max(2f, Width / 8f);
            var area = new RectangleF(grosor, grosor, Width - 2 * grosor - 1, Height - 2 * grosor - 1);
            using var fondo = new Pen(Color.FromArgb(45, ForeColor), grosor);
            using var arco = new Pen(ForeColor, grosor) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            e.Graphics.DrawEllipse(fondo, area);
            e.Graphics.DrawArc(arco, area, _angle, 100);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _timer.Dispose();
            base.Dispose(disposing);
        }
    }
}
