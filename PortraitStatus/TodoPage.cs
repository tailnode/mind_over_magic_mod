using System;
using System.Collections.Generic;
using System.Text;
using Model;
using UnityEngine;

namespace PortraitStatus
{
    public partial class Plugin
    {
        private void LoadTodos()
        {
            if (string.IsNullOrEmpty(todoData.Value)) return;
            try
            {
                foreach (string record in todoData.Value.Split('|')) todos.Add(ReadTodoRecord(record));
            }
            catch (FormatException error)
            {
                todos.Clear();
                todoDataValid = false;
                Logger.LogError("Could not read todo list; saved data was preserved: " + error.Message);
            }
        }

        private static TodoItem ReadTodoRecord(string record)
        {
            if (record.Length < 3 || (record[0] != '0' && record[0] != '1') || record[1] != ':')
                throw new FormatException("Invalid todo record");
            return new TodoItem
            {
                Text = Encoding.UTF8.GetString(Convert.FromBase64String(record.Substring(2))),
                Done = record[0] == '1'
            };
        }

        private bool SelectCurrentTodoList()
        {
            Simulation simulation = Simulation.Instance;
            string schoolGuid = simulation == null ? null : simulation.SchoolGuid;
            if (string.IsNullOrEmpty(schoolGuid))
            {
                todoSchoolGuid = null; todoData = null; todos.Clear(); editing = false;
                return false;
            }
            if (todoSchoolGuid == schoolGuid && todoData != null) return true;
            todoSchoolGuid = schoolGuid;
            todos.Clear(); todoDataValid = true; editing = false; todoScroll = Vector2.zero; draggingIndex = dropIndex = -1;
            string key = "School_" + BitConverter.ToString(Encoding.UTF8.GetBytes(schoolGuid)).Replace("-", "");
            todoData = Config.Bind("Todo by school", key, "", "Todo items for this school (encoded UTF-8).");
            LoadTodos();
            return true;
        }

        private void SaveTodos()
        {
            if (!todoDataValid) return;
            var records = new List<string>();
            foreach (TodoItem item in todos) records.Add((item.Done ? "1:" : "0:") + Convert.ToBase64String(Encoding.UTF8.GetBytes(item.Text)));
            todoData.Value = string.Join("|", records.ToArray());
        }

        private void DrawTodos()
        {
            GUI.DrawTexture(new Rect(30, 110, 560, 1), borderTexture);
            bool hasSchool = SelectCurrentTodoList();
            if (!hasSchool || !todoDataValid)
            {
                GUI.Label(new Rect(35, 135, 550, 70), hasSchool ? UiText.TodoReadError : UiText.TodoLoadSchool, labelStyle);
                if (GUI.Button(new Rect(405, 329, 170, 42), UiText.Close, buttonStyle)) panelOpen = false;
                return;
            }
            if (!editing && GUI.Button(new Rect(405, 118, 170, 38), UiText.AddTodo, buttonStyle)) { editing = true; editingIndex = -1; editText = ""; }
            if (editing)
            {
                GUI.DrawTexture(new Rect(34, 119, 345, 40), borderTexture);
                GUI.SetNextControlName("TodoText");
                editText = GUI.TextField(new Rect(36, 121, 341, 36), editText, 120, textStyle);
                if (GUI.Button(new Rect(389, 119, 85, 40), UiText.Save, buttonStyle))
                {
                    string text = editText.Trim();
                    if (text.Length > 0)
                    {
                        if (editingIndex < 0) todos.Add(new TodoItem { Text = text });
                        else if (editingIndex < todos.Count) todos[editingIndex].Text = text;
                        SaveTodos(); editing = false; GUI.FocusControl(null);
                    }
                }
                if (GUI.Button(new Rect(483, 119, 92, 40), UiText.Cancel, buttonStyle)) { editing = false; GUI.FocusControl(null); }
            }
            Rect area = new Rect(35, 170, 550, 155);
            float contentHeight = Mathf.Max(area.height, todos.Count * 44f);
            todoScroll = GUI.BeginScrollView(area, todoScroll, new Rect(0, 0, 525, contentHeight));
            int deleteIndex = -1, moveFrom = -1, moveTo = -1;
            for (int i = 0; i < todos.Count; i++)
            {
                TodoItem item = todos[i]; float y = i * 44f;
                Rect handle = new Rect(0, y + 2, 30, 36);
                GUI.Label(handle, "≡", checkStyle);
                int dragControl = GUIUtility.GetControlID(FocusType.Passive);
                Event ev = Event.current;
                EventType dragEvent = ev.GetTypeForControl(dragControl);
                if (dragEvent == EventType.MouseDown && ev.button == 0 && handle.Contains(ev.mousePosition))
                {
                    draggingIndex = dropIndex = i; GUIUtility.hotControl = dragControl; ev.Use();
                }
                else if (GUIUtility.hotControl == dragControl && draggingIndex == i && dragEvent == EventType.MouseDrag)
                {
                    dropIndex = Mathf.Clamp(Mathf.FloorToInt(ev.mousePosition.y / 44f), 0, todos.Count - 1); ev.Use();
                }
                else if (GUIUtility.hotControl == dragControl && draggingIndex == i && dragEvent == EventType.MouseUp && ev.button == 0)
                {
                    moveFrom = draggingIndex; moveTo = dropIndex; draggingIndex = dropIndex = -1; GUIUtility.hotControl = 0; ev.Use();
                }
                if (dropIndex == i && draggingIndex >= 0) GUI.DrawTexture(new Rect(0, y, 515, 2), thumbTexture);
                Rect checkHit = new Rect(31, y + 2, 38, 36);
                Rect checkBox = new Rect(38, y + 8, 24, 24);
                GUI.DrawTexture(checkBox, borderTexture);
                GUI.DrawTexture(new Rect(checkBox.x + 2, checkBox.y + 2, 20, 20), item.Done ? buttonTexture : panelTexture);
                if (item.Done) GUI.Label(new Rect(checkBox.x - 1, checkBox.y - 2, 26, 27), "✓", checkStyle);
                if (GUI.Button(checkHit, GUIContent.none, GUIStyle.none)) { item.Done = !item.Done; SaveTodos(); }
                GUI.Label(new Rect(75, y + 2, 260, 36), item.Text, item.Done ? mutedStyle : itemStyle);
                if (GUI.Button(new Rect(345, y + 2, 80, 36), UiText.Edit, buttonStyle)) { editing = true; editingIndex = i; editText = item.Text; }
                if (GUI.Button(new Rect(433, y + 2, 80, 36), UiText.Delete, buttonStyle)) deleteIndex = i;
            }
            GUI.EndScrollView();
            if (deleteIndex >= 0)
            {
                todos.RemoveAt(deleteIndex);
                if (editing && editingIndex == deleteIndex) { editing = false; editingIndex = -1; GUI.FocusControl(null); }
                else if (editingIndex > deleteIndex) editingIndex--;
                SaveTodos();
            }
            else if (moveFrom >= 0 && moveTo >= 0 && moveFrom != moveTo)
            {
                TodoItem moving = todos[moveFrom];
                TodoItem editingItem = editingIndex >= 0 && editingIndex < todos.Count ? todos[editingIndex] : null;
                todos.RemoveAt(moveFrom); todos.Insert(moveTo, moving);
                if (editingItem != null) editingIndex = todos.IndexOf(editingItem);
                SaveTodos();
            }
            if (todos.Count == 0 && !editing) GUI.Label(new Rect(48, 195, 450, 35), UiText.NoTodos, mutedStyle);
            GUI.Label(new Rect(38, 337, 350, 25), UiText.TodoHint, mutedStyle);
            if (GUI.Button(new Rect(405, 329, 170, 42), UiText.Close, buttonStyle)) { panelOpen = false; editing = false; GUI.FocusControl(null); }
        }    }
}
