using System.Collections.Generic;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

/// <summary>
/// The Inspector of a shop's item name: the name, a Search button that opens a list with a search box over the
/// whole item database (name, price, class), and a line with the price / class of the chosen item.
/// </summary>
[CustomPropertyDrawer(typeof(ItemSearchAttribute))]
public class ItemSearchDrawer : PropertyDrawer
{
    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        return EditorGUIUtility.singleLineHeight * 2f + 4f;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        var target = property.serializedObject.targetObject;
        TextAsset db = target is ShopData sd ? sd.itemDatabase : target is UnitData ud ? ud.ItemDatabaseFile : null;
        if (db == null) db = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/items.srpg.json");
        float line = EditorGUIUtility.singleLineHeight;

        var top = new Rect(position.x, position.y, position.width, line);
        var buttonRect = new Rect(top.xMax - 70f, top.y, 70f, line);
        var fieldRect = new Rect(top.x, top.y, top.width - 74f, line);

        EditorGUI.BeginProperty(position, label, property);
        EditorGUI.BeginChangeCheck();
        string typed = EditorGUI.TextField(fieldRect, "Item", property.stringValue);
        if (EditorGUI.EndChangeCheck()) property.stringValue = typed;

        if (GUI.Button(buttonRect, "Search"))
        {
            if (db == null) Debug.LogWarning("[Shop] This shop has no item database assigned.");
            else
            {
                SerializedObject so = property.serializedObject; string path = property.propertyPath;
                PopupWindow.Show(buttonRect, new ItemSearchPopup(db, picked =>
                {
                    so.Update();
                    so.FindProperty(path).stringValue = picked.name;
                    so.ApplyModifiedProperties();
                }));
            }
        }

        // info line
        var info = new Rect(position.x, position.y + line + 2f, position.width, line);
        DbItem item = db != null ? ItemDatabase.Find(db, property.stringValue) : null;
        if (string.IsNullOrEmpty(property.stringValue)) EditorGUI.LabelField(info, " ", "No item chosen.");
        else if (db == null) EditorGUI.LabelField(info, " ", "No database.");
        else if (item == null) EditorGUI.LabelField(info, " ", "Not found in the database!");
        else EditorGUI.LabelField(info, " ", item.price + " gold" + (item.@class != null && item.@class.Length > 0 ? "  |  " + string.Join(", ", item.@class) : ""));
        EditorGUI.EndProperty();
    }
}

/// <summary>When the item database file is changed, the cached copy is dropped so shops see the new data.</summary>
public class ItemDatabaseWatcher : AssetPostprocessor
{
    static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        foreach (string p in imported)
            if (p.EndsWith("items.srpg.json")) { ItemDatabase.Invalidate(); return; }
    }
}

/// <summary>The dropdown: a search box and the matching items; click one to choose it.</summary>
public class ItemSearchPopup : PopupWindowContent
{
    readonly TextAsset _db;
    readonly System.Action<DbItem> _picked;
    readonly SearchField _search = new SearchField();
    string _query = "";
    Vector2 _scroll;
    List<DbItem> _results = new List<DbItem>();
    bool _focus = true;

    public ItemSearchPopup(TextAsset db, System.Action<DbItem> picked)
    {
        _db = db; _picked = picked;
        Refilter();
    }

    public override Vector2 GetWindowSize() { return new Vector2(460f, 420f); }

    void Refilter()
    {
        _results.Clear();
        string q = _query.Trim().ToLowerInvariant();
        foreach (DbItem i in ItemDatabase.All(_db))
        {
            if (i == null || string.IsNullOrEmpty(i.name)) continue;
            if (q.Length == 0 || i.name.ToLowerInvariant().Contains(q)) _results.Add(i);
            if (_results.Count >= 300) break;   // enough to scroll; narrow the search for more
        }
    }

    public override void OnGUI(Rect rect)
    {
        if (_focus) { _search.SetFocus(); _focus = false; }
        string newQuery = _search.OnGUI(new Rect(4, 4, rect.width - 8, 20), _query);
        if (newQuery != _query) { _query = newQuery; Refilter(); }

        GUILayout.Space(26f);
        int total = ItemDatabase.All(_db).Count;
        EditorGUILayout.LabelField(_results.Count + (_results.Count >= 300 ? "+" : "") + " of " + total + " items", EditorStyles.miniLabel);

        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        foreach (DbItem i in _results)
        {
            string cls = i.@class != null && i.@class.Length > 0 ? "  [" + string.Join(", ", i.@class) + "]" : "";
            if (GUILayout.Button(i.name + "   -   " + i.price + " g" + cls, EditorStyles.label))
            {
                _picked(i);
                editorWindow.Close();
                GUIUtility.ExitGUI();
            }
        }
        EditorGUILayout.EndScrollView();
    }
}
