using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using Pixora.Core;
using Pixora.Ocr;

namespace Pixora.UI
{
    public partial class EditorWindow : Window
    {
        public EditorWindow(string text)
        {
            InitializeComponent();
            Body.FlowDirection = TextUtils.IsRtl(text) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            Body.TextChanged += (s, e) => UpdateCount();
            Body.Text = text;
            CopyButton.Click += (s, e) =>
            {
                if (ClipboardHelper.SetText(Body.SelectionLength > 0 ? Body.SelectedText : Body.Text)) Toast.Show("متن کپی شد");
            };
            JoinButton.Click += (s, e) => Body.Text = Regex.Replace(Body.Text, @"\s*[\r\n]+\s*", " ");
            SaveButton.Click += (s, e) => Save();
            Loaded += (s, e) => { Activate(); Body.Focus(); };
        }

        private void UpdateCount()
        {
            var words = Body.Text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries).Length;
            Count.Text = $"{words} کلمه، {Body.Text.Length} نویسه";
        }

        private void Save()
        {
            var dialog = new Microsoft.Win32.SaveFileDialog { Filter = "Text|*.txt", FileName = "pixora.txt" };
            if (dialog.ShowDialog(this) != true) return;
            try
            {
                File.WriteAllText(dialog.FileName, Body.Text, new UTF8Encoding(true));
                Toast.Show("فایل ذخیره شد");
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Log.Error("save text", error);
                Toast.Show("ذخیره نشد. پوشه دیگری انتخاب کنید.");
            }
        }
    }
}
