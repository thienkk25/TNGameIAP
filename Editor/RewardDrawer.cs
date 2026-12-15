using UnityEditor;
using UnityEngine;

namespace TNGame.IAP.Editor
{
    /// <summary>
    /// Shows only the fields a reward type needs, plus a one-line explanation.
    /// (Chỉ hiện các ô cần cho từng loại phần thưởng, kèm một dòng giải thích.)
    /// </summary>
    [CustomPropertyDrawer(typeof(Reward))]
    internal sealed class RewardDrawer : PropertyDrawer
    {
        private static readonly GUIContent TypeLabel = new GUIContent("Type",
            "Item: add amount. Unlock: own forever. Timed: active for a duration. Custom: call your code. " +
            "(Item: cộng dồn. Unlock: mở khoá vĩnh viễn. Timed: có thời hạn. Custom: gọi code của bạn.)");

        private static readonly GUIContent AmountLabel = new GUIContent("Amount", "Added per purchase. (Số lượng cộng mỗi lần mua.)");

        private static readonly GUIContent DurationLabel = new GUIContent("Duration",
            "Added per purchase; buying again extends it. (Thời gian cộng mỗi lần mua; mua tiếp thì cộng dồn.)");

        private static readonly GUIContent DataLabel = new GUIContent("Data",
            "Any text passed to your handler, e.g. a hero id or JSON. (Dữ liệu tuỳ ý gửi cho handler, ví dụ id nhân vật hoặc JSON.)");

        private static float Line => EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            var type = (RewardType)property.FindPropertyRelative("type").enumValueIndex;
            var lines = type == RewardType.Unlock ? 3 : 4; // type, id, [value], hint
            return lines * Line;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            var typeProp = property.FindPropertyRelative("type");
            var idProp = property.FindPropertyRelative("itemId");
            var amountProp = property.FindPropertyRelative("amount");
            var durationProp = property.FindPropertyRelative("durationMinutes");
            var dataProp = property.FindPropertyRelative("data");

            var row = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
            EditorGUI.PropertyField(row, typeProp, TypeLabel);
            var type = (RewardType)typeProp.enumValueIndex;

            row.y += Line;
            EditorGUI.PropertyField(row, idProp, IdLabel(type));
            var id = string.IsNullOrEmpty(idProp.stringValue) ? "?" : idProp.stringValue;

            string hint;
            switch (type)
            {
                case RewardType.Unlock:
                    hint = "Unlocks \"" + id + "\" forever, no stacking. Check: GameIAP.HasItem(\"" + id + "\")";
                    break;

                case RewardType.Timed:
                    row.y += Line;
                    DrawDuration(row, durationProp);
                    hint = "\"" + id + "\" active for " + Reward.FormatDuration(System.TimeSpan.FromMinutes(durationProp.longValue)) +
                           ", buying again adds time. Check: GameIAP.HasTimed(\"" + id + "\")";
                    break;

                case RewardType.Custom:
                    row.y += Line;
                    EditorGUI.PropertyField(row, dataProp, DataLabel);
                    hint = "Sent to GameIAP.SetCustomRewardHandler: reward.ItemId = \"" + id + "\", reward.Data";
                    break;

                default:
                    row.y += Line;
                    EditorGUI.PropertyField(row, amountProp, AmountLabel);
                    hint = "Adds " + amountProp.longValue + " \"" + id + "\" every purchase. Check: GameIAP.GetItem(\"" + id + "\")";
                    break;
            }

            row.y += Line;
            var hintRect = EditorGUI.IndentedRect(row);
            hintRect.xMin += EditorGUIUtility.labelWidth - EditorGUI.indentLevel * 15f;
            EditorGUI.LabelField(hintRect, hint, EditorStyles.miniLabel);

            EditorGUI.EndProperty();
        }

        private static GUIContent IdLabel(RewardType type)
        {
            switch (type)
            {
                case RewardType.Unlock: return new GUIContent("Unlock Id", "What is unlocked, e.g. skin_dragon. (Thứ được mở khoá.)");
                case RewardType.Timed: return new GUIContent("Timed Id", "e.g. xp_x2, season_pass. (Ví dụ xp_x2, season_pass.)");
                case RewardType.Custom: return new GUIContent("Reward Id", "Your own id, e.g. hero. (Id do bạn đặt, ví dụ hero.)");
                default: return new GUIContent("Item Id", "e.g. gem, coin. (Ví dụ gem, coin.)");
            }
        }

        private static void DrawDuration(Rect row, SerializedProperty minutesProp)
        {
            var field = EditorGUI.PrefixLabel(row, DurationLabel);
            var total = System.Math.Max(0, minutesProp.longValue);
            var days = (int)(total / 1440);
            var hours = (int)(total % 1440 / 60);
            var minutes = (int)(total % 60);

            var indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            var w = field.width / 3f;
            EditorGUI.BeginChangeCheck();
            days = Unit(new Rect(field.x, field.y, w - 2, field.height), days, "d");
            hours = Unit(new Rect(field.x + w, field.y, w - 2, field.height), hours, "h");
            minutes = Unit(new Rect(field.x + 2 * w, field.y, w - 2, field.height), minutes, "m");
            if (EditorGUI.EndChangeCheck())
                minutesProp.longValue = System.Math.Max(0, days) * 1440L + System.Math.Max(0, hours) * 60L + System.Math.Max(0, minutes);
            EditorGUI.indentLevel = indent;
        }

        private static int Unit(Rect rect, int value, string unit)
        {
            const float unitWidth = 14f;
            var result = EditorGUI.IntField(new Rect(rect.x, rect.y, rect.width - unitWidth, rect.height), value);
            EditorGUI.LabelField(new Rect(rect.xMax - unitWidth + 2, rect.y, unitWidth, rect.height), unit, EditorStyles.miniLabel);
            return result;
        }
    }
}
