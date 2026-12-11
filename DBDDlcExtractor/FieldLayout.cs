using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

using LightWinUI3;






namespace DBDDlcExtractor
{
    /* Small grey text under a field, wraps to the width it gets and grows to fit. */
    public class HintLabel : LightLabel
    {
        public HintLabel()
        {
            this.AutoSize = false;
            this.TextStyle = TextStyle.Caption;
            this.TextLevel = TextLevel.Secondary;
        }


        [Category("Appearance")]
        [Description("Draws the text in the accent color instead of the secondary text color.")]
        [DefaultValue(false)]
        public bool IsHighlighted
        {
            get { return this.TextLevel == TextLevel.Accent; }
            set { this.TextLevel = value ? TextLevel.Accent : TextLevel.Secondary; }
        }


        private void FitHeight()
        {
            if (this.Width <= 1)
                return;

            int height = this.GetPreferredSize(new Size(this.Width, 0)).Height;
            if (height != this.Height)
                this.Height = height;
        }


        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            this.FitHeight();
        }


        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            this.FitHeight();
        }


        protected override void OnRightToLeftChanged(EventArgs e)
        {
            base.OnRightToLeftChanged(e);
            this.TextAlign = this.RightToLeft == RightToLeft.Yes ? ContentAlignment.TopRight : ContentAlignment.TopLeft;
        }
    }






    /* The WinUI form pattern: a header above the field, an optional button beside it and an optional hint below. */
    public static class FieldLayout
    {
        private static int Scale(int value, float scale)
        {
            return (int)Math.Round(value * scale);
        }


        /*
            * Sets the gaps of a grid of field blocks for the current scale, the designer holds them at 100%.
            * 8 pixels between two blocks of one row and 12 under a block, a block without a gap under it, like the action buttons, keeps none.
        */
        public static void ApplyMargins(TableLayoutPanel grid, float scale)
        {
            foreach (Control block in grid.Controls)
            {
                int column = grid.GetColumn(block);
                int columnSpan = grid.GetColumnSpan(block);

                int left = column > 0 ? Scale(8, scale) : 0;
                int right = column + columnSpan < grid.ColumnCount ? Scale(8, scale) : 0;
                int bottom = block.Margin.Bottom > 0 ? Scale(12, scale) : 0;
                block.Margin = new Padding(left, 0, right, bottom);

                TableLayoutPanel field = block as TableLayoutPanel;
                if (field != null)
                    ApplyFieldMargins(field, scale);
            }
        }


        /* A field block: the header in the first row, the field and an optional button in the second, an optional hint in the third. */
        private static void ApplyFieldMargins(TableLayoutPanel block, float scale)
        {
            foreach (Control control in block.Controls)
            {
                int column = block.GetColumn(control);
                int row = block.GetRow(control);

                if (row == 0)
                    control.Margin = new Padding(0, 0, 0, Scale(8, scale));
                else if (row == 1 && column == 0)
                    control.Margin = Padding.Empty;
                else if (row == 1)
                    control.Margin = new Padding(Scale(8, scale), 0, 0, 0);
                else
                    control.Margin = new Padding(0, Scale(4, scale), 0, 0);
            }
        }


        /* Light controls report their preferred size but don't resize themselves, these fit them after a text change. */
        public static void FitWidth(Control control, int minimumWidth)
        {
            control.Width = Math.Max(minimumWidth, control.GetPreferredSize(Size.Empty).Width);
        }
    }
}
