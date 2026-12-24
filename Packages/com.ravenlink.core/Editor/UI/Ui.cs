using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RavenLink
{
    abstract class RavenView : VisualElement
    {
        public abstract void Refresh();
    }

    sealed class RavenSwitch : Button
    {
        readonly Func<bool> read;

        public RavenSwitch(VisualElement parent, string icon, string title, string hint, Func<bool> read, Action<bool> write)
        {
            this.read = read;
            RemoveFromClassList(ussClassName);
            AddToClassList("rl-switch");
            Ui.Icon(this, icon, Ui.AccentLight, 14f);
            var column = Ui.Box(this, "rl-switch-text");
            Ui.Text(column, title, "rl-text rl-strong");
            if (hint != null) Ui.Text(column, hint, "rl-sub");
            Ui.Box(Ui.Box(this, "rl-knob-track"), "rl-knob");
            clicked += () =>
            {
                write(!read());
                Sync();
            };
            parent.Add(this);
            Sync();
        }

        public void Sync()
        {
            EnableInClassList("rl-switch--on", read());
        }
    }

    static class Ui
    {
        public static Color Dim => new Color32(0x9a, 0xa2, 0xb1, 255);
        public static Color Light => new Color32(0xe7, 0xe9, 0xee, 255);
        public static Color Accent => new Color32(0x5b, 0x8f, 0xd6, 255);
        public static Color AccentLight => new Color32(0xa9, 0xc8, 0xf2, 255);
        public static Color Good => new Color32(0x5f, 0xd0, 0x8a, 255);
        public static Color Warn => new Color32(0xe6, 0xb9, 0x56, 255);
        public static Color Bad => new Color32(0xe5, 0x6b, 0x6b, 255);

        public static void Theme(VisualElement root)
        {
            root.AddToClassList("rl");
            var sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(McpIcons.PackagePath + "/Editor/UI/RavenLink.uss");
            if (sheet != null) root.styleSheets.Add(sheet);
        }

        public static VisualElement Box(VisualElement parent, string classes)
        {
            var element = new VisualElement();
            Classes(element, classes);
            parent.Add(element);
            return element;
        }

        public static Label Text(VisualElement parent, string text, string classes)
        {
            var label = new Label(text) { enableRichText = false };
            Classes(label, classes);
            parent.Add(label);
            return label;
        }

        public static Image Icon(VisualElement parent, string name, Color tint, float size)
        {
            var image = new Image
            {
                image = name == null ? McpIcons.Logo : McpIcons.Bootstrap(name),
                tintColor = tint,
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            image.style.width = size;
            image.style.height = size;
            image.style.flexShrink = 0f;
            parent.Add(image);
            return image;
        }

        public static Button Button(VisualElement parent, string classes, string icon, string label, Action clicked)
        {
            var button = new UnityEngine.UIElements.Button(clicked);
            button.RemoveFromClassList(UnityEngine.UIElements.Button.ussClassName);
            Classes(button, classes);
            if (icon != null) Icon(button, icon, Light, 13f);
            if (label != null)
            {
                var text = Text(button, label, "rl-text");
                text.pickingMode = PickingMode.Ignore;
                if (icon != null) text.style.marginLeft = 5f;
            }
            parent.Add(button);
            return button;
        }

        public static Button Copy(VisualElement parent, Func<string> text, string label)
        {
            Button button = null;
            button = Button(parent, "rl-btn rl-btn--quiet", "clipboard", label, () =>
            {
                GUIUtility.systemCopyBuffer = text();
                var caption = button.Q<Label>();
                if (caption == null) return;
                caption.text = "Copied";
                button.schedule.Execute(() => caption.text = label).StartingIn(1600);
            });
            return button;
        }

        public static VisualElement Card(VisualElement parent, string icon, string title)
        {
            var card = Box(parent, "rl-card");
            if (title == null) return card;
            var head = Box(card, "rl-row");
            Icon(head, icon, AccentLight, 14f);
            Text(head, title, "rl-heading");
            return card;
        }

        public static void Separator(VisualElement parent)
        {
            Box(parent, "rl-separator");
        }

        public static Label Stat(VisualElement row, string name)
        {
            var tile = Box(row, "rl-card rl-stat");
            Text(tile, name, "rl-sub");
            return Text(tile, "-", "rl-stat-value");
        }

        public static Label Info(VisualElement card, string name)
        {
            var row = Box(card, "rl-info");
            Text(row, name, "rl-sub rl-info-label");
            return Text(row, "-", "rl-text rl-grow");
        }

        public static void Show(VisualElement element, bool visible)
        {
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public static void Set(TextElement label, string text)
        {
            if (label.text != text) label.text = text;
        }

        public static string Ago(double seconds)
        {
            if (seconds < 60) return "just now";
            if (seconds < 3600) return (int)(seconds / 60) + " min ago";
            return (int)(seconds / 3600) + " h ago";
        }

        static void Classes(VisualElement element, string classes)
        {
            if (classes == null) return;
            foreach (var name in classes.Split(' ')) element.AddToClassList(name);
        }
    }
}
