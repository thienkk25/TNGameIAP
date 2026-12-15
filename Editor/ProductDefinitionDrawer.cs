using UnityEditor;
using UnityEngine;

namespace TNGame.IAP.Editor
{
    /// <summary>
    /// Shows only the fields that apply: a Consumable hides "Is Vip" and "Entitlement Id"; an Apple Only product hides
    /// "Google Product Id" and a Google Only product hides "Apple Product Id". If an old value is still set there,
    /// the field stays visible with a one-click fix.
    /// (Chỉ hiện ô áp dụng: Consumable ẩn "Is Vip" và "Entitlement Id"; Apple Only ẩn "Google Product Id", Google Only
    /// ẩn "Apple Product Id". Nếu ô đó còn giá trị cũ thì vẫn hiện, kèm nút sửa một chạm.)
    /// </summary>
    [CustomPropertyDrawer(typeof(ProductDefinition))]
    internal sealed class ProductDefinitionDrawer : PropertyDrawer
    {
        private const float FixHeight = 38f;
        private static float Spacing => EditorGUIUtility.standardVerticalSpacing;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            var height = EditorGUIUtility.singleLineHeight;
            if (!property.isExpanded) return height;

            ForEachChild(property, (child, fix) =>
            {
                height += Spacing + EditorGUI.GetPropertyHeight(child, true);
                if (fix != null) height += Spacing + FixHeight;
            });
            return height;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            var row = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
            property.isExpanded = EditorGUI.Foldout(row, property.isExpanded, label, true);
            if (property.isExpanded)
            {
                EditorGUI.indentLevel++;
                var y = row.yMax;
                ForEachChild(property, (child, fix) =>
                {
                    var h = EditorGUI.GetPropertyHeight(child, true);
                    EditorGUI.PropertyField(new Rect(position.x, y + Spacing, position.width, h), child, true);
                    y += Spacing + h;

                    if (fix == null) return;
                    var box = EditorGUI.IndentedRect(new Rect(position.x, y + Spacing, position.width, FixHeight));
                    y += Spacing + FixHeight;
                    DrawFix(box, child, fix);
                });
                EditorGUI.indentLevel--;
            }

            EditorGUI.EndProperty();
        }

        /// <summary>
        /// Visits the visible children, skipping fields that do not apply. The second argument is a fix message
        /// for a field that does not apply but still holds a value. (Duyệt các ô; bỏ qua ô không áp dụng.)
        /// </summary>
        private static void ForEachChild(SerializedProperty property, System.Action<SerializedProperty, string> visit)
        {
            var consumable = (ProductType)property.FindPropertyRelative("type").enumValueIndex == ProductType.Consumable;
            var platforms = (ProductPlatforms)property.FindPropertyRelative("platforms").enumValueIndex;

            var child = property.Copy();
            var end = property.GetEndProperty();
            if (!child.NextVisible(true)) return;
            while (!SerializedProperty.EqualContents(child, end))
            {
                string fix = null;
                switch (child.name)
                {
                    case "isVip" when consumable:
                        fix = "Consumable cannot be VIP (it is used up). Untick, or change Type to Non Consumable / Subscription.\n" +
                              "(Gói tiêu hao không làm VIP được. Bỏ tick, hoặc đổi Type sang Non Consumable / Subscription.)";
                        break;
                    case "entitlementId" when consumable:
                        fix = "Consumable does not use Entitlement Id; what the player gets goes in Rewards.\n" +
                              "(Gói tiêu hao không dùng Entitlement Id; thứ người chơi nhận nằm ở Rewards.)";
                        break;
                    case "googleProductId" when platforms == ProductPlatforms.AppleOnly:
                        fix = "Apple Only: Google Product Id is not used. Clear it, or set Platforms to All.\n" +
                              "(Chỉ Apple: không dùng Google Product Id. Xoá đi, hoặc đặt Platforms = All.)";
                        break;
                    case "appleProductId" when platforms == ProductPlatforms.GoogleOnly:
                        fix = "Google Only: Apple Product Id is not used. Clear it, or set Platforms to All.\n" +
                              "(Chỉ Google: không dùng Apple Product Id. Xoá đi, hoặc đặt Platforms = All.)";
                        break;
                }

                // A field that does not apply is hidden, unless it still holds a value. (Ô không áp dụng thì ẩn, trừ khi còn giá trị.)
                if (fix == null) visit(child, null);
                else if (HasValue(child)) visit(child, fix);
                if (!child.NextVisible(false)) break;
            }
        }

        private static bool HasValue(SerializedProperty field)
        {
            return field.propertyType == SerializedPropertyType.Boolean ? field.boolValue : !string.IsNullOrEmpty(field.stringValue);
        }

        private static void DrawFix(Rect box, SerializedProperty field, string message)
        {
            const float buttonWidth = 56f;
            var indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            EditorGUI.HelpBox(new Rect(box.x, box.y, box.width - buttonWidth - 4, box.height), message, MessageType.Warning);
            if (GUI.Button(new Rect(box.xMax - buttonWidth, box.y + (box.height - 20f) / 2f, buttonWidth, 20f),
                    new GUIContent("Clear", "Remove this value. (Xoá giá trị này.)")))
            {
                if (field.propertyType == SerializedPropertyType.Boolean) field.boolValue = false;
                else field.stringValue = string.Empty;
                field.serializedObject.ApplyModifiedProperties();
            }

            EditorGUI.indentLevel = indent;
        }
    }
}
