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

        private static GUIStyle s_hintStyle;

        // Width of the hint area from the last repaint, used to size the wrapped text. (Độ rộng vùng gợi ý lần vẽ trước.)
        private float _hintWidth;

        private static float Line => EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;

        private static GUIStyle HintStyle
        {
            get
            {
                if (s_hintStyle == null)
                    s_hintStyle = new GUIStyle(EditorStyles.miniLabel) { wordWrap = true, padding = new RectOffset(2, 2, 1, 2) };
                return s_hintStyle;
            }
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            var type = (RewardType)property.FindPropertyRelative("type").enumValueIndex;
            var fieldLines = type == RewardType.Unlock ? 2 : 3; // type, id, [value]
            var width = _hintWidth > 1f ? _hintWidth : EditorGUIUtility.currentViewWidth - 90f;
            return fieldLines * Line + HintHeight(Hint(property), width) + EditorGUIUtility.standardVerticalSpacing;
        }

        private static float HintHeight(string hint, float width)
        {
            return HintStyle.CalcHeight(new GUIContent(hint), Mathf.Max(60f, width));
        }

        /// <summary>Two lines: what it does, then how to check it in code. (Dòng 1: làm gì. Dòng 2: kiểm tra bằng code.)</summary>
        private static string Hint(SerializedProperty property)
        {
            var id = property.FindPropertyRelative("itemId").stringValue;
            if (string.IsNullOrEmpty(id)) id = "?";

            switch ((RewardType)property.FindPropertyRelative("type").enumValueIndex)
            {
                case RewardType.Unlock:
                    return "Unlocks \"" + id + "\" forever, buying again does not stack.\n" +
                           "Check: GameIAP.HasItem(\"" + id + "\")";
                case RewardType.Timed:
                    var duration = System.TimeSpan.FromMinutes(System.Math.Max(0, property.FindPropertyRelative("durationMinutes").longValue));
                    return "\"" + id + "\" is active for " + Reward.FormatDuration(duration) + ", buying again adds time.\n" +
                           "Check: GameIAP.HasTimed(\"" + id + "\"), GameIAP.GetTimeLeft(\"" + id + "\")";
                case RewardType.Custom:
                    return "Calls your code with reward.ItemId = \"" + id + "\" and reward.Data.\n" +
                           "Register: GameIAP.SetCustomRewardHandler(reward => ...) in Awake";
                default:
                    return "Adds " + property.FindPropertyRelative("amount").longValue + " \"" + id + "\" every purchase.\n" +
                           "Check: GameIAP.GetItem(\"" + id + "\")";
            }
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

            switch (type)
            {
                case RewardType.Unlock:
                    break;

                case RewardType.Timed:
                    row.y += Line;
                    DrawDuration(row, durationProp);
                    break;

                case RewardType.Custom:
                    row.y += Line;
                    EditorGUI.PropertyField(row, dataProp, DataLabel);
                    break;

                default:
                    row.y += Line;
                    EditorGUI.PropertyField(row, amountProp, AmountLabel);
                    break;
            }

            // Full-width, wrapped and selectable so the code line can be copied. (Rộng hết dòng, tự xuống dòng, bôi đen để copy code.)
            var hintRect = EditorGUI.IndentedRect(new Rect(position.x, row.y + Line, position.width, 0f));
            var hint = Hint(property);
            hintRect.height = HintHeight(hint, hintRect.width);
            if (Event.current.type == EventType.Repaint && Mathf.Abs(_hintWidth - hintRect.width) > 0.5f)
            {
                _hintWidth = hintRect.width;
                // Height depends on the width: ask the inspector to lay out again. (Chiều cao phụ thuộc độ rộng: vẽ lại.)
                UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
            }

            var indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            EditorGUI.SelectableLabel(hintRect, hint, HintStyle);
            EditorGUI.indentLevel = indent;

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
