// Minimal MVVM helpers (no external packages).
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace KR2Launcher.ViewModels
{
    public abstract class ObservableObject : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        protected void Raise([CallerMemberName] string name = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        protected bool Set<T>(ref T field, T value, [CallerMemberName] string name = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return false;
            field = value;
            Raise(name);
            return true;
        }
    }

    public sealed class RelayCommand : ICommand
    {
        readonly Action<object> run;
        readonly Func<object, bool> can;

        public RelayCommand(Action run, Func<bool> can = null)
            : this(_ => run(), can == null ? null : new Func<object, bool>(_ => can())) { }

        public RelayCommand(Action<object> run, Func<object, bool> can)
        {
            this.run = run;
            this.can = can;
        }

        public event EventHandler CanExecuteChanged
        {
            add { CommandManager.RequerySuggested += value; }
            remove { CommandManager.RequerySuggested -= value; }
        }

        public bool CanExecute(object parameter) { return can == null || can(parameter); }
        public void Execute(object parameter) { if (CanExecute(parameter)) run(parameter); }
    }

    /// A setting picked from a fixed list with ◀ / ▶ (game-style selector instead of a combo box).
    public sealed class Choice : ObservableObject
    {
        public sealed class Item
        {
            public string Text;
            public object Value;
            public Item(string text, object value) { Text = text; Value = value; }
        }

        readonly List<Item> items = new List<Item>();
        int index;

        public string Label { get; }
        public string Hint { get; }
        public ICommand PrevCommand { get; }
        public ICommand NextCommand { get; }
        public event Action Changed;

        public Choice(string label, string hint = null)
        {
            Label = label;
            Hint = hint;
            PrevCommand = new RelayCommand(() => Step(-1));
            NextCommand = new RelayCommand(() => Step(1));
        }

        public Choice Add(string text, object value) { items.Add(new Item(text, value)); return this; }

        public void AddIfMissing(string text, object value)
        {
            foreach (var i in items) if (Equals(i.Value, value)) return;
            items.Add(new Item(text, value));
            Raise(nameof(Position));
        }

        public string Text => items.Count == 0 ? "" : items[index].Text;
        public object Value => items.Count == 0 ? null : items[index].Value;
        public string Position => items.Count <= 1 ? "" : (index + 1) + " / " + items.Count;

        public void Step(int d)
        {
            if (items.Count == 0) return;
            index = (index + d + items.Count) % items.Count;
            Notify();
        }

        /// Selects the item with this value; if it isn't in the list, adds it (keeps custom ini values).
        public void Select(object value, string textIfMissing = null)
        {
            for (int i = 0; i < items.Count; i++)
                if (Equals(items[i].Value, value)) { index = i; Notify(); return; }
            items.Add(new Item(textIfMissing ?? Convert.ToString(value), value));
            index = items.Count - 1;
            Notify();
        }

        void Notify()
        {
            Raise(nameof(Text));
            Raise(nameof(Value));
            Raise(nameof(Position));
            Changed?.Invoke();
        }
    }

    /// An on/off setting drawn as a custom switch.
    public sealed class Toggle : ObservableObject
    {
        bool on;
        public string Label { get; }
        public string Hint { get; }
        public event Action Changed;
        public Toggle(string label, string hint = null) { Label = label; Hint = hint; }
        public bool On
        {
            get => on;
            set { if (Set(ref on, value)) Changed?.Invoke(); }
        }
    }
}
