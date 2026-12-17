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
    }
}
