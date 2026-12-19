using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SCtoolGui
{
    /// <summary>色の選択肢1つ（見本＋名前）。「カスタム」だけは後から色が変わる。</summary>
    public sealed class ColorChoice : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public ColorChoice(string name, string hex, Brush swatch)
        {
            Name = name;
            Hex = hex;
            Swatch = swatch;
        }

        public string Name { get; }

        /// <summary>"#RRGGBB"。空なら既定の色（カスタムの場合は、まだ選んでいない）。</summary>
        public string Hex { get; private set; }

        public Brush Swatch { get; private set; }

        public void SetColor(string hex, Brush swatch)
        {
            Hex = hex;
            Swatch = swatch;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Swatch)));
        }

        // 読み上げなどで項目の名前として使われる
        public override string ToString() => Name;
    }

    /// <summary>
    /// 詳細設定の色の選択欄（コンボボックス＋自由に選ぶボタン）。
    /// 選択肢の最後が「カスタム」で、まだ色を選んでいないときに選ぶと色選択ダイアログを開く。
    /// </summary>
    public sealed class OverlayColorField
    {
        private readonly Window _owner;
        private readonly ComboBox _combo;
        private readonly Func<string, Brush> _swatchOf;
        private readonly IReadOnlyList<OverlayColorPreset> _presets;
        private readonly string _dialogInitialForDefault;
        private readonly List<ColorChoice> _choices;
        private readonly ColorChoice _custom;

        private bool _suppress;
        private int _prevIndex;

        /// <summary>選んだ色が変わったとき。</summary>
        public event Action? Changed;

        /// <param name="dialogInitialForDefault">既定の色のときに、色選択ダイアログで最初に選んでおく色。</param>
        public OverlayColorField(Window owner, ComboBox combo, Button pickButton,
            IReadOnlyList<OverlayColorPreset> presets, Func<string, Brush> swatchOf, string dialogInitialForDefault)
        {
            _owner = owner;
            _combo = combo;
            _presets = presets;
            _swatchOf = swatchOf;
            _dialogInitialForDefault = dialogInitialForDefault;

            _custom = new ColorChoice(UiText.Color_Custom, "", Brushes.Transparent);
            _choices = presets.Select(p => new ColorChoice(p.Name, p.Hex, swatchOf(p.Hex))).ToList();
            _choices.Add(_custom);

            combo.ItemsSource = _choices;
            combo.SelectedIndex = 0;
            combo.SelectionChanged += (_, _) => OnSelectionChanged();
            pickButton.Click += (_, _) => PickColor(Hex);
        }

        private int CustomIndex => _choices.Count - 1;

        /// <summary>いま選んでいる色（"#RRGGBB"、既定なら空）。</summary>
        public string Hex => (_combo.SelectedItem as ColorChoice)?.Hex ?? "";

        /// <summary>設定の色を選んだ状態にする（Changed は発生させない）。</summary>
        public void Load(string? hex)
        {
            string normalized = OverlayAppearanceLogic.Normalize(hex);
            int preset = OverlayAppearanceLogic.IndexOfPreset(_presets, normalized);
            if (preset < 0) _custom.SetColor(normalized, _swatchOf(normalized));
            SelectSilently(preset >= 0 ? preset : CustomIndex);
        }

        private void SelectSilently(int index)
        {
            _suppress = true;
            try { _combo.SelectedIndex = index; }
            finally { _suppress = false; }
            _prevIndex = index;
        }

        private void OnSelectionChanged()
        {
            if (_suppress) return;

            if (_combo.SelectedIndex == CustomIndex && _custom.Hex.Length == 0)
            {
                // まだ色を決めていない「カスタム」は、その場で選んでもらう（取り消したら元の選択のまま）。
                // ドロップダウンが閉じきってからダイアログを開く。
                int prev = _prevIndex;
                SelectSilently(prev);
                _combo.Dispatcher.BeginInvoke(new Action(() => PickColor(_choices[prev].Hex)),
                    System.Windows.Threading.DispatcherPriority.Background);
                return;
            }

            _prevIndex = _combo.SelectedIndex;
            Changed?.Invoke();
        }

        /// <summary>色選択ダイアログを開く。選択肢と同じ色を選んだらその選択肢、それ以外は「カスタム」にする。</summary>
        private void PickColor(string initialHex)
        {
            string? picked = ColorPickerDialog.Pick(_owner, initialHex.Length > 0 ? initialHex : _dialogInitialForDefault);
            if (picked == null) return;

            Load(picked);
            Changed?.Invoke();
        }
    }
}
