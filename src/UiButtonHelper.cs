using System;
using System.Windows;
using System.Windows.Controls;
using Wpf.Ui.Controls;
using Button = Wpf.Ui.Controls.Button;

namespace FakutoriSaveManager
{
    // Element UI 风格按钮：统一内边距、圆角与最小高度，避免文字挤压按钮边缘。
    internal static class UiButtonHelper
    {
        // 主按钮：蓝色实心，用于主要操作（如“重新检测”）。
        public static Button Primary(string text, Action onClick)
        {
            var button = new Button
            {
                Content = text,
                Appearance = ControlAppearance.Primary,
                Padding = new Thickness(16, 8, 16, 8),
                MinHeight = 32,
                CornerRadius = new CornerRadius(6),
                FontSize = 13,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            button.Click += delegate { onClick?.Invoke(); };
            return button;
        }

        // 默认按钮：描边/次背景，用于次要操作（如“打开目录”“删除”）。
        public static Button Default(string text, Action onClick)
        {
            var button = new Button
            {
                Content = text,
                Appearance = ControlAppearance.Secondary,
                Padding = new Thickness(16, 8, 16, 8),
                MinHeight = 32,
                CornerRadius = new CornerRadius(6),
                FontSize = 13,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            button.Click += delegate { onClick?.Invoke(); };
            return button;
        }

        // 文字按钮：透明底，用于通知面板头部等紧凑位置（Element UI 的 text button 风格）。
        public static Button Link(string text, Action onClick)
        {
            var button = new Button
            {
                Content = text,
                Appearance = ControlAppearance.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(8, 4, 8, 4),
                MinHeight = 26,
                CornerRadius = new CornerRadius(6),
                FontSize = 12,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            button.Click += delegate { onClick?.Invoke(); };
            return button;
        }
    }
}
