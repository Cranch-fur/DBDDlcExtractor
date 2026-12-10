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






    /* Builds the WinUI form pattern: a header above the field, an optional button beside it and an optional hint below. */
    public static class FieldLayout
    {
        private static int Scale(int value, float scale)
        {
            return (int)Math.Round(value * scale);
        }


        public static TableLayoutPanel CreateGrid(int columns)
        {
            TableLayoutPanel grid = new TableLayoutPanel();
            grid.Dock = DockStyle.Top;
            grid.AutoSize = true;
            grid.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            grid.BackColor = Color.Transparent;
            grid.Margin = Padding.Empty;
            grid.Padding = Padding.Empty;
            grid.ColumnCount = columns;

            for (int i = 0; i < columns; i++)
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / columns));

            return grid;
        }


        public static TableLayoutPanel CreateField(LightLabel header, Control field, Control button, HintLabel hint, float scale)
        {
            TableLayoutPanel block = new TableLayoutPanel();
            block.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            block.AutoSize = true;
            block.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            block.BackColor = Color.Transparent;
            block.Margin = new Padding(0, 0, 0, Scale(12, scale));
            block.Padding = Padding.Empty;
            block.ColumnCount = 2;
            block.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            block.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));


            header.Margin = new Padding(0, 0, 0, Scale(8, scale));
            block.Controls.Add(header, 0, 0);
            block.SetColumnSpan(header, 2);

            field.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            field.Margin = Padding.Empty;
            block.Controls.Add(field, 0, 1);

            if (button != null)
            {
                button.Anchor = AnchorStyles.Left;
                button.Margin = new Padding(Scale(8, scale), 0, 0, 0);
                block.Controls.Add(button, 1, 1);
            }
            else
            {
                block.SetColumnSpan(field, 2);
            }

            if (hint != null)
            {
                hint.Anchor = AnchorStyles.Left | AnchorStyles.Right;
                hint.Margin = new Padding(0, Scale(4, scale), 0, 0);
                block.Controls.Add(hint, 0, 2);
                block.SetColumnSpan(hint, 2);
            }


            return block;
        }


        public static void AddBlock(TableLayoutPanel grid, Control block, int column, int columnSpan, float scale)
        {
            int row = column == 0 ? grid.RowCount++ : grid.RowCount - 1;

            if (row >= grid.RowStyles.Count)
                grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            /* The gap between two blocks of one row. */
            Padding margin = block.Margin;
            margin.Left = column > 0 ? Scale(8, scale) : 0;
            margin.Right = column + columnSpan < grid.ColumnCount ? Scale(8, scale) : 0;
            block.Margin = margin;

            grid.Controls.Add(block, column, row);
            grid.SetColumnSpan(block, columnSpan);
        }


        /* Light controls report their preferred size but don't resize themselves, these fit them after a text change. */
        public static void FitWidth(Control control, int minimumWidth)
        {
            control.Width = Math.Max(minimumWidth, control.GetPreferredSize(Size.Empty).Width);
        }
    }
}
