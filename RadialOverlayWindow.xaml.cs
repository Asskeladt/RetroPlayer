using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;
using Brushes = System.Windows.Media.Brushes;
using FontFamily = System.Windows.Media.FontFamily;

namespace RetroPlayer
{
    public class RadialSlotInfo
    {
        public int Slot { get; set; }
        public string Label { get; set; } = "EMPTY";
        public string Kind { get; set; } = "SOUND";
    }

    public partial class RadialOverlayWindow : Window
    {
        private List<RadialSlotInfo> _slots = new();
        private int _selectedIndex = -1;
        private Color _accent = Color.FromRgb(62, 255, 125); // #3EFF7D
        private Color _bg = Color.FromArgb(220, 4, 11, 6);

        public RadialOverlayWindow()
        {
            InitializeComponent();
        }

        public void SetAccentHex(string hexAccent, string? hexBg = null)
        {
            try
            {
                var c = (Color)System.Windows.Media.ColorConverter.ConvertFromString(hexAccent);
                _accent = c;
                if (!string.IsNullOrWhiteSpace(hexBg))
                {
                    var b = (Color)System.Windows.Media.ColorConverter.ConvertFromString(hexBg);
                    _bg = Color.FromArgb(220, b.R, b.G, b.B);
                }
            }
            catch
            {
                _accent = Color.FromRgb(62, 255, 125);
                _bg = Color.FromArgb(220, 4, 11, 6);
            }
            Redraw();
        }

        public void UpdateSlots(List<RadialSlotInfo> slots)
        {
            _slots = slots;
            Redraw();
        }

        public void UpdateCursor(Point screenPoint)
        {
            double cx = Left + Width / 2.0;
            double cy = Top + Height / 2.0;
            double dx = screenPoint.X - cx;
            double dy = screenPoint.Y - cy;
            double dist = Math.Sqrt(dx * dx + dy * dy);
            int newIdx = -1;
            if (dist >= 32)
            {
                double angle = Math.Atan2(dy, dx) * 180.0 / Math.PI;
                angle = (angle + 90 + 22.5 + 360) % 360;
                newIdx = (int)(angle / 45.0) % 8;
            }
            if (newIdx != _selectedIndex)
            {
                _selectedIndex = newIdx;
                Redraw();
            }
        }

        public int GetSelectedSlot() => _selectedIndex >= 0 ? _selectedIndex + 1 : -1;

        private void Redraw()
        {
            WheelCanvas.Children.Clear();
            double cx = 220, cy = 220;
            var accentBrush = new SolidColorBrush(_accent);
            var bgBrush = new SolidColorBrush(_bg);
            var dimBrush = new SolidColorBrush(Color.FromArgb(145, _accent.R, _accent.G, _accent.B));

            var outer = new Ellipse
            {
                Width = 396,
                Height = 396,
                Fill = bgBrush,
                Stroke = accentBrush,
                StrokeThickness = 2
            };
            Canvas.SetLeft(outer, cx - 198);
            Canvas.SetTop(outer, cy - 198);
            WheelCanvas.Children.Add(outer);

            var inner = new Ellipse
            {
                Width = 88,
                Height = 88,
                Fill = new SolidColorBrush(Color.FromArgb(245, 4, 11, 6)),
                Stroke = accentBrush,
                StrokeThickness = 2
            };
            Canvas.SetLeft(inner, cx - 44);
            Canvas.SetTop(inner, cy - 44);
            WheelCanvas.Children.Add(inner);

            var centerTxt = new TextBlock
            {
                Text = _selectedIndex >= 0 ? $"SLOT {_selectedIndex + 1}" : "RADIAL",
                Foreground = accentBrush,
                FontFamily = new FontFamily("Consolas"),
                FontWeight = FontWeights.Bold,
                FontSize = 13,
                Width = 84,
                TextAlignment = TextAlignment.Center
            };
            Canvas.SetLeft(centerTxt, cx - 42);
            Canvas.SetTop(centerTxt, cy - 9);
            WheelCanvas.Children.Add(centerTxt);

            for (int i = 0; i < 8; i++)
            {
                double rad = (i * 45.0 - 90.0) * Math.PI / 180.0;
                double sx = cx + Math.Cos(rad) * 134;
                double sy = cy + Math.Sin(rad) * 134;
                bool isSel = i == _selectedIndex;
                var info = i < _slots.Count ? _slots[i] : new RadialSlotInfo { Slot = i + 1, Label = "EMPTY", Kind = "SND" };

                var box = new Border
                {
                    Width = 108,
                    Height = 44,
                    Background = isSel ? accentBrush : new SolidColorBrush(Color.FromArgb(200, 0, 0, 0)),
                    BorderBrush = isSel ? Brushes.White : dimBrush,
                    BorderThickness = new Thickness(isSel ? 2 : 1),
                    Padding = new Thickness(4)
                };
                var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                stack.Children.Add(new TextBlock
                {
                    Text = $"[{i + 1}] {info.Kind}",
                    Foreground = isSel ? Brushes.Black : dimBrush,
                    FontFamily = new FontFamily("Consolas"),
                    FontWeight = FontWeights.Bold,
                    FontSize = 10,
                    TextAlignment = TextAlignment.Center
                });
                stack.Children.Add(new TextBlock
                {
                    Text = info.Label.Length > 12 ? info.Label.Substring(0, 12) : info.Label,
                    Foreground = isSel ? Brushes.Black : accentBrush,
                    FontFamily = new FontFamily("Consolas"),
                    FontWeight = FontWeights.Bold,
                    FontSize = 11,
                    TextAlignment = TextAlignment.Center
                });
                box.Child = stack;
                Canvas.SetLeft(box, sx - 54);
                Canvas.SetTop(box, sy - 22);
                WheelCanvas.Children.Add(box);
            }
        }
    }
}
