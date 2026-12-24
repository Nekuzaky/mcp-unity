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
            Ui.Icon(this, icon, 14f);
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
        public static void Theme(VisualElement root)
        {
            root.AddToClassList("rl");
            var sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(McpIcons.PackagePath + "/Editor/UI/RavenLink.uss");
            if (sheet != null) root.styleSheets.Add(sheet);
            Follow(root);
        }

        public static void Follow(VisualElement root)
        {
            root.EnableInClassList("rl-light", !EditorGUIUtility.isProSkin);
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

        public static Image Logo(VisualElement parent, float size)
        {
            return Picture(parent, McpIcons.Logo, size);
        }

        public static Image Icon(VisualElement parent, string name, float size)
        {
            var image = Picture(parent, McpIcons.Bootstrap(name), size);
            image.AddToClassList("rl-icon");
            return image;
        }

        static Image Picture(VisualElement parent, Texture2D texture, float size)
        {
            var image = new Image
            {
                image = texture,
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
            if (icon != null) Icon(button, icon, 13f);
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
            Icon(head, icon, 14f);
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
