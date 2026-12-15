using UnityEditor;
using UnityEngine;

namespace TNGame.IAP.Editor
{
    /// <summary>
    /// Shows only the fields that fit the product type: a Consumable hides "Is Vip" and "Entitlement Id".
    /// If an old value is still set there, the field stays visible with a one-click fix.
    /// (Chỉ hiện ô hợp với loại sản phẩm: Consumable ẩn "Is Vip" và "Entitlement Id". Nếu ô đó còn giá trị cũ
    /// thì vẫn hiện, kèm nút sửa một chạm.)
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

            var child = property.Copy();
            var end = property.GetEndProperty();
            if (!child.NextVisible(true)) return;
            while (!SerializedProperty.EqualContents(child, end))
            {
                string fix = null;
                var show = true;
                if (consumable)
                {
                    switch (child.name)
                    {
                        case "isVip":
                            show = child.boolValue;
                            fix = "Consumable cannot be VIP (it is used up). Untick, or change Type to Non Consumable / Subscription.\n" +
                                  "(Gói tiêu hao không làm VIP được. Bỏ tick, hoặc đổi Type sang Non Consumable / Subscription.)";
                            break;
                        case "entitlementId":
                            show = !string.IsNullOrEmpty(child.stringValue);
                            fix = "Consumable does not use Entitlement Id; what the player gets goes in Rewards.\n" +
                                  "(Gói tiêu hao không dùng Entitlement Id; thứ người chơi nhận nằm ở Rewards.)";
                            break;
                    }
                }

                if (show) visit(child, consumable && fix != null ? fix : null);
                if (!child.NextVisible(false)) break;
            }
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
