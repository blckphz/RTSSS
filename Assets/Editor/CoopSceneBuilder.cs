using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// One-time builders for local co-op scene objects. They create ordinary
// scene GameObjects (copies of what is already there) and wire them up;
// afterwards arrange them by hand and save the scene. Both can be undone
// with Ctrl+Z.
//
//   Tools > Co-op Setup   (with MainMenuScene or GameScene open)
public static class CoopSceneBuilder
{
    // Where player 2's copies go, relative to player 1's.
    private const float UiOffsetX = 420f;
    private const float WorldOffsetX = 3f;

    // One menu item for all co-op scene setup. It does what fits the open
    // scene(s) and skips what is already there:
    //   MainMenuScene: player 2's hero (clickable) + the co-op panel
    //   GameScene:     the reward "Player X picks" label + the ready label
    [MenuItem("Tools/Co-op Setup")]
    private static void SetUpEverything()
    {
        log.Clear();

        bool menu = Object.FindFirstObjectByType<MainMenuClassSelector>(FindObjectsInactive.Include) != null;
        bool game = Object.FindFirstObjectByType<RoundManager>(FindObjectsInactive.Include) != null ||
                    Object.FindFirstObjectByType<UpgradeChoiceUI>(FindObjectsInactive.Include) != null;

        if (!menu && !game)
        {
            EditorUtility.DisplayDialog("Co-op Setup", "Open MainMenuScene or GameScene first.", "OK");
            return;
        }

        if (menu)
        {
            log.Add("— MainMenuScene —");
            BuildPlayerSlots();
            BuildCoopPanel();
            PlaceCoopPanel();
            BuildMainMenuModes();
        }

        if (game)
        {
            log.Add("— GameScene —");
            BuildRewardLabel();
            BuildReadyLabel();
        }

        log.Add("\nSave the scene(s) when it looks right. Ctrl+Z undoes each step.");
        EditorUtility.DisplayDialog("Co-op Setup", string.Join("\n\n", log), "OK");
    }

    private static readonly System.Collections.Generic.List<string> log =
        new System.Collections.Generic.List<string>();

    // The steps report here instead of each opening its own dialog.
    private static bool Say(string title, string message, string ok)
    {
        log.Add(message);
        return true;
    }
    private static void BuildPlayerSlots()
    {
        squadsetter picker = null;
        squadsetter oldPlayerTwo = null;

        foreach (squadsetter setter in Object.FindObjectsByType<squadsetter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (setter.PlayerIndex == 0)
                picker = setter;
            else
                oldPlayerTwo = setter;
        }

        MainMenuClassSelector selector = Object.FindFirstObjectByType<MainMenuClassSelector>(FindObjectsInactive.Include);

        if (picker == null || selector == null)
        {
            Say("Co-op", "Open MainMenuScene first (needs the squadsetter and MainMenuClassSelector).", "OK");
            return;
        }

        // Player 1's class bar: the parent of the arrows calling next.
        Transform classBar = null;

        foreach (Button button in Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
            {
                if (button.onClick.GetPersistentTarget(i) == picker &&
                    button.onClick.GetPersistentMethodName(i) == nameof(squadsetter.onNextButtonPressed) &&
                    button.GetComponentInParent<FieldNotesPanel>(true) == null)
                {
                    classBar = button.transform.parent;
                }
            }
        }

        Canvas canvas = classBar != null ? classBar.GetComponentInParent<Canvas>(true) : null;

        if (classBar == null || canvas == null)
        {
            Say("Co-op", "Could not find the class bar (arrows calling onNextButtonPressed).", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Build Co-op Player Slots");
        int group = Undo.GetCurrentGroup();

        // The older two-picker setup goes: one picker edits both players now.
        if (oldPlayerTwo != null)
            Undo.DestroyObjectImmediate(oldPlayerTwo.gameObject);

        GameObject oldRoot = FindInScene("Player2Picker");

        if (oldRoot != null)
            Undo.DestroyObjectImmediate(oldRoot);

        GameObject oldSlots = FindInScene("CoopPlayerSlots");

        if (oldSlots != null)
            Undo.DestroyObjectImmediate(oldSlots);

        TMP_Text fontSource = picker.characterNameText;

        // --- Player 2's hero and pet in the world (kept if already built)
        GameObject worldRoot = FindInScene("Player2World");

        if (worldRoot == null)
        {
            worldRoot = new GameObject("Player2World");
            Undo.RegisterCreatedObjectUndo(worldRoot, "Player 2 world");
            CopyWorld(picker.PlayerWorld, worldRoot.transform, "PlayerObject P2");
            CopyWorld(picker.PetWorld, worldRoot.transform, "Pet P2");
        }

        Transform hero2 = worldRoot.transform.Find("PlayerObject P2");
        Transform pet2 = worldRoot.transform.Find("Pet P2");

        // --- Clicking a hero opens the notes and the class bar for that
        // player: player 2's hero joins the SelectionCanvasManager.
        SelectionCanvasManager selection = Object.FindFirstObjectByType<SelectionCanvasManager>(FindObjectsInactive.Include);

        foreach (SelectionCanvasManager candidate in Object.FindObjectsByType<SelectionCanvasManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            SerializedObject data = new SerializedObject(candidate);

            if (data.FindProperty("object1.targetSprite").objectReferenceValue != null)
                selection = candidate;
        }

        if (selection != null && hero2 != null)
        {
            SerializedObject selectionData = new SerializedObject(selection);
            GameObject outline1 = selectionData.FindProperty("object1.outline").objectReferenceValue as GameObject;
            GameObject outline2 = null;

            Transform existingOutline = worldRoot.transform.Find("Outline P2");

            if (existingOutline != null)
                outline2 = existingOutline.gameObject;
            else if (outline1 != null)
                outline2 = CopyWorld(outline1, worldRoot.transform, "Outline P2");

            selectionData.FindProperty("object2.targetSprite").objectReferenceValue = hero2.GetComponent<SpriteRenderer>();
            selectionData.FindProperty("object2.targetCollider").objectReferenceValue = hero2.GetComponent<Collider2D>();
            selectionData.FindProperty("object2.outline").objectReferenceValue = outline2;
            selectionData.FindProperty("object2.info").objectReferenceValue =
                selectionData.FindProperty("object1.info").objectReferenceValue;
            selectionData.FindProperty("picker").objectReferenceValue = picker;
            selectionData.ApplyModifiedProperties();
        }

        // --- Co-op toggle (kept if already built)
        Toggle toggle = null;
        GameObject toggleObject = FindInScene("CoopToggle");

        if (toggleObject != null)
            toggle = toggleObject.GetComponent<Toggle>();

        if (toggle == null)
        {
            toggleObject = DefaultControls.CreateToggle(new DefaultControls.Resources());
            Undo.RegisterCreatedObjectUndo(toggleObject, "Co-op toggle");
            toggleObject.name = "CoopToggle";
            toggleObject.transform.SetParent(canvas.transform, false);
            ((RectTransform)toggleObject.transform).anchoredPosition =
                ((RectTransform)classBar).anchoredPosition + new Vector2(0f, -140f);

            Text legacyLabel = toggleObject.GetComponentInChildren<Text>(true);

            if (legacyLabel != null)
            {
                GameObject labelObject = legacyLabel.gameObject;
                Object.DestroyImmediate(legacyLabel);
                TextMeshProUGUI label = labelObject.AddComponent<TextMeshProUGUI>();
                label.text = "Co-op";
                label.fontSize = 24;

                if (fontSource != null)
                    label.font = fontSource.font;
            }

            toggle = toggleObject.GetComponent<Toggle>();
            toggle.isOn = false;
        }

        // --- Wire the picker and the New Game screen
        SerializedObject pickerData = new SerializedObject(picker);
        pickerData.FindProperty("player2World").objectReferenceValue = hero2 != null ? hero2.gameObject : null;
        pickerData.FindProperty("player2PetWorld").objectReferenceValue = pet2 != null ? pet2.gameObject : null;
        pickerData.FindProperty("playerSlotLabels").arraySize = 0;
        pickerData.ApplyModifiedProperties();

        SerializedObject selectorData = new SerializedObject(selector);
        selectorData.FindProperty("coopToggle").objectReferenceValue = toggle;
        selectorData.FindProperty("coopPickerRoot").objectReferenceValue = null;
        selectorData.FindProperty("coopWorldRoot").objectReferenceValue = worldRoot;
        selectorData.ApplyModifiedProperties();

        worldRoot.SetActive(false);

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(selector.gameObject.scene);
        Selection.activeGameObject = worldRoot;

        Say(
            "Co-op",
            "Set up: Player2World (player 2's hero, pet and outline) and CoopToggle, wired to the class picker. " +
            (selection == null ? "No SelectionCanvasManager found, so heroes are not clickable yet.\n\n" : "\n\n") +
            "Tick Co-op, click a hero: the field notes and class bar now edit that player's pick. " +
            "Move Player2World / the toggle where you like and save the scene.",
            "OK");
    }

    private static GameObject FindInScene(string name)
    {
        foreach (Transform transform in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (transform.name == name && transform.gameObject.scene.IsValid())
                return transform.gameObject;
        }

        return null;
    }
    // The co-op panel (Solo / Local / Online, Host / Join, code, status)
    // was first put at the top right of the world-space class select
    // canvas, which is far outside the camera. This moves it next to the
    // Co-op toggle, at the toggle's size, just above it. Once it sits there
    // (or you moved it there yourself) it is left alone.
    // Main menu: "New Game" and "Load" become "Single Player" and
    // "Multi Player". Both lead to the class select (the New Game button's
    // own click); Single Player hides the co-op panel, Multi Player shows it.
    // Continue moves to the class select as its own button (a copy of the
    // Battle button), shown only when there's a save to continue.
    private static void BuildMainMenuModes()
    {
        CoopLobbyUI lobby = Object.FindFirstObjectByType<CoopLobbyUI>(FindObjectsInactive.Include);
        MainMenuClassSelector selector = Object.FindFirstObjectByType<MainMenuClassSelector>(FindObjectsInactive.Include);

        if (lobby == null || selector == null)
        {
            Say("Co-op", "Main menu modes: needs the co-op panel and MainMenuClassSelector.", "OK");
            return;
        }

        GameObject single = FindInScene("SinglePlayerButton") ?? FindInScene("NewGameButton");
        GameObject multi = FindInScene("MultiPlayerButton") ?? FindButtonCalling("BeginLoadingSavedRun");

        if (single == null || multi == null ||
            single.GetComponent<Button>() == null || multi.GetComponent<Button>() == null)
        {
            Say("Co-op", "Main menu modes: couldn't find the New Game and Load buttons.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Main Menu Modes");
        int group = Undo.GetCurrentGroup();

        Button singleButton = single.GetComponent<Button>();
        Button multiButton = multi.GetComponent<Button>();

        // Multi Player: the same click as New Game (to the class select).
        if (multi.name != "MultiPlayerButton")
        {
            SerializedObject from = new SerializedObject(singleButton);
            SerializedObject to = new SerializedObject(multiButton);
            to.CopyFromSerializedProperty(from.FindProperty("m_OnClick"));
            to.ApplyModifiedProperties();
        }

        AddListenerOnce(singleButton, lobby, nameof(CoopLobbyUI.ChooseSinglePlayer), lobby.ChooseSinglePlayer);
        AddListenerOnce(multiButton, lobby, nameof(CoopLobbyUI.ChooseMultiPlayer), lobby.ChooseMultiPlayer);

        Rename(single, "SinglePlayerButton", "Single Player");
        Rename(multi, "MultiPlayerButton", "Multi Player");

        // Continue in the class select, next to Battle.
        SerializedObject selectorData = new SerializedObject(selector);
        SerializedProperty continueProperty = selectorData.FindProperty("continueButton");
        GameObject battle = FindInScene("BattleButton");

        if (continueProperty.objectReferenceValue == null && battle != null)
        {
            GameObject continueObject = FindInScene("ContinueButton");

            if (continueObject == null)
            {
                continueObject = Object.Instantiate(battle, battle.transform.parent);
                Undo.RegisterCreatedObjectUndo(continueObject, "Continue button");
                continueObject.name = "ContinueButton";

                RectTransform battleRect = (RectTransform)battle.transform;
                RectTransform continueRect = (RectTransform)continueObject.transform;
                continueRect.anchoredPosition = battleRect.anchoredPosition +
                    new Vector2(0f, -battleRect.sizeDelta.y * battleRect.localScale.y * 1.3f);

                // Its own click comes from MainMenuClassSelector (Continue).
                SerializedObject buttonData = new SerializedObject(continueObject.GetComponent<Button>());
                buttonData.FindProperty("m_OnClick.m_PersistentCalls.m_Calls").arraySize = 0;
                buttonData.ApplyModifiedProperties();

                foreach (TMP_Text text in continueObject.GetComponentsInChildren<TMP_Text>(true))
                    text.text = "Continue";
            }

            continueProperty.objectReferenceValue = continueObject.GetComponent<Button>();
            selectorData.ApplyModifiedProperties();
            Say("Co-op", "Added ContinueButton under Battle (shown only when there's a save).", "OK");
        }

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(single.scene);

        Say("Co-op", "Main menu: New Game -> Single Player, Load -> Multi Player (both open the class select). Check the button texts fit.", "OK");
    }

    private static GameObject FindButtonCalling(string method)
    {
        foreach (Button button in Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
            {
                if (button.onClick.GetPersistentMethodName(i) == method && button.gameObject.scene.IsValid())
                    return button.gameObject;
            }
        }

        return null;
    }

    private static void AddListenerOnce(Button button, Object target, string method, UnityAction action)
    {
        for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
        {
            if (button.onClick.GetPersistentTarget(i) == target && button.onClick.GetPersistentMethodName(i) == method)
                return;
        }

        Undo.RecordObject(button, "Menu button click");
        UnityEventTools.AddPersistentListener(button.onClick, action);
    }

    private static void Rename(GameObject button, string objectName, string label)
    {
        Undo.RecordObject(button, "Rename menu button");
        button.name = objectName;

        foreach (TMP_Text text in button.GetComponentsInChildren<TMP_Text>(true))
        {
            Undo.RecordObject(text, "Menu button text");
            text.text = label;
        }
    }
    private static void PlaceCoopPanel()
    {
        CoopLobbyUI lobby = Object.FindFirstObjectByType<CoopLobbyUI>(FindObjectsInactive.Include);
        MainMenuClassSelector selector = Object.FindFirstObjectByType<MainMenuClassSelector>(FindObjectsInactive.Include);

        if (lobby == null || selector == null)
            return;

        // The online menu is a screen of its own now: nothing to place.
        if (lobby.GetComponent<Canvas>() != null)
            return;

        Toggle toggle = new SerializedObject(selector).FindProperty("coopToggle").objectReferenceValue as Toggle;

        if (toggle == null)
        {
            Say("Co-op", "CoopPanel: no Co-op toggle to place it next to.", "OK");
            return;
        }

        RectTransform panel = lobby.transform as RectTransform;
        RectTransform toggleRect = toggle.transform as RectTransform;

        if (panel == null || toggleRect == null || toggleRect.parent == null)
            return;

        if (panel.parent == toggleRect.parent || panel.IsChildOf(toggleRect.parent))
        {
            Say("Co-op", "CoopPanel is already next to the Co-op toggle (left as it is).", "OK");
            return;
        }

        Undo.SetTransformParent(panel, toggleRect.parent, "Place Co-op Panel");
        Undo.RecordObject(panel, "Place Co-op Panel");

        // The same size per pixel as the toggle's text.
        float scale = toggleRect.localScale.x;
        panel.localScale = Vector3.one * scale;
        panel.localRotation = Quaternion.identity;

        // Bottom centre of the panel just above the toggle.
        panel.anchorMin = toggleRect.anchorMin;
        panel.anchorMax = toggleRect.anchorMax;
        panel.pivot = new Vector2(0.5f, 0f);

        float toggleTop = toggleRect.anchoredPosition.y +
                          toggleRect.sizeDelta.y * (1f - toggleRect.pivot.y) * toggleRect.localScale.y;

        panel.anchoredPosition3D = new Vector3(
            toggleRect.anchoredPosition.x,
            toggleTop + 10f * scale,
            0f);

        // Drawn on top of the class select art.
        panel.SetAsLastSibling();

        EditorSceneManager.MarkSceneDirty(panel.gameObject.scene);

        Say("Co-op", "Moved CoopPanel next to the Co-op toggle (it was outside the camera). Move or scale it in the Scene view if you want it elsewhere.", "OK");
    }
    private static void BuildCoopPanel()
    {
        if (Object.FindFirstObjectByType<CoopLobbyUI>(FindObjectsInactive.Include) != null)
        {
            Say("Co-op", "There already is a CoopLobbyUI in the scene.", "OK");
            return;
        }

        squadsetter picker = null;

        foreach (squadsetter setter in Object.FindObjectsByType<squadsetter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (setter.PlayerIndex == 0)
                picker = setter;
        }

        MainMenuClassSelector selector = Object.FindFirstObjectByType<MainMenuClassSelector>(FindObjectsInactive.Include);
        Canvas canvas = picker != null && picker.characterNameText != null
            ? picker.characterNameText.GetComponentInParent<Canvas>(true)
            : null;

        // The class select canvas: where the class bar's arrows are.
        foreach (Button button in Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            for (int i = 0; picker != null && i < button.onClick.GetPersistentEventCount(); i++)
            {
                if (button.onClick.GetPersistentTarget(i) == picker &&
                    button.onClick.GetPersistentMethodName(i) == nameof(squadsetter.onNextButtonPressed))
                {
                    canvas = button.GetComponentInParent<Canvas>(true);
                }
            }
        }

        if (selector == null || canvas == null)
        {
            Say("Co-op", "Open MainMenuScene first (needs the class picker and MainMenuClassSelector).", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Build Co-op Panel");
        int group = Undo.GetCurrentGroup();

        TMP_FontAsset font = picker != null && picker.characterNameText != null ? picker.characterNameText.font : null;

        // --- Panel, top right of the class select screen
        GameObject panel = NewUi("CoopPanel", canvas.transform);
        RectTransform panelRect = (RectTransform)panel.transform;
        panelRect.anchorMin = panelRect.anchorMax = panelRect.pivot = new Vector2(1f, 1f);
        panelRect.anchoredPosition = new Vector2(-30f, -30f);
        panelRect.sizeDelta = new Vector2(420f, 300f);

        Image background = panel.AddComponent<Image>();
        background.color = new Color(0f, 0f, 0f, 0.45f);

        Label(panel.transform, "Title", "CO-OP", font, 30, new Vector2(0f, -10f), new Vector2(400f, 40f));

        Button solo = NewButton(panel.transform, "SoloButton", "Solo", font, new Vector2(-135f, -65f), new Vector2(125f, 44f));
        Button local = NewButton(panel.transform, "LocalButton", "Local", font, new Vector2(0f, -65f), new Vector2(125f, 44f));
        Button online = NewButton(panel.transform, "OnlineButton", "Online", font, new Vector2(135f, -65f), new Vector2(125f, 44f));

        // --- Online part (hidden until Online is picked)
        GameObject onlineRoot = NewUi("Online", panel.transform);
        Stretch((RectTransform)onlineRoot.transform);

        Button host = NewButton(onlineRoot.transform, "HostButton", "Host", font, new Vector2(-135f, -125f), new Vector2(125f, 44f));
        Button join = NewButton(onlineRoot.transform, "JoinButton", "Join", font, new Vector2(135f, -125f), new Vector2(125f, 44f));

        GameObject codeObject = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources());
        Undo.RegisterCreatedObjectUndo(codeObject, "Code box");
        codeObject.name = "JoinCodeInput";
        codeObject.transform.SetParent(onlineRoot.transform, false);
        Place((RectTransform)codeObject.transform, new Vector2(0f, -125f), new Vector2(130f, 44f));
        TMP_InputField code = codeObject.GetComponent<TMP_InputField>();
        code.characterLimit = 8;

        if (code.placeholder is TMP_Text placeholder)
            placeholder.text = "Code";

        Button leave = NewButton(onlineRoot.transform, "LeaveButton", "Leave", font, new Vector2(0f, -180f), new Vector2(160f, 40f));

        // --- Status line
        TMP_Text status = Label(panel.transform, "Status", "", font, 20, new Vector2(0f, -230f), new Vector2(400f, 60f));
        status.textWrappingMode = TextWrappingModes.Normal;

        // --- The Co-op toggle the menu already listens to (made if missing)
        SerializedObject selectorData = new SerializedObject(selector);
        Toggle toggle = selectorData.FindProperty("coopToggle").objectReferenceValue as Toggle;

        if (toggle == null)
        {
            GameObject toggleObject = NewUi("CoopToggle", panel.transform);
            toggle = toggleObject.AddComponent<Toggle>();
            selectorData.FindProperty("coopToggle").objectReferenceValue = toggle;
            selectorData.ApplyModifiedProperties();
        }

        // The panel's buttons set it now, so the old checkbox can hide.
        Undo.RecordObject(toggle.gameObject, "Hide co-op toggle");
        toggle.isOn = false;
        toggle.gameObject.SetActive(toggle.transform.IsChildOf(panel.transform) ? true : false);

        // --- Wire the panel
        CoopLobbyUI lobby = Undo.AddComponent<CoopLobbyUI>(panel);
        SerializedObject lobbyData = new SerializedObject(lobby);
        lobbyData.FindProperty("soloButton").objectReferenceValue = solo;
        lobbyData.FindProperty("localButton").objectReferenceValue = local;
        lobbyData.FindProperty("onlineButton").objectReferenceValue = online;
        lobbyData.FindProperty("coopToggle").objectReferenceValue = toggle;
        lobbyData.FindProperty("onlineRoot").objectReferenceValue = onlineRoot;
        lobbyData.FindProperty("hostButton").objectReferenceValue = host;
        lobbyData.FindProperty("joinButton").objectReferenceValue = join;
        lobbyData.FindProperty("leaveButton").objectReferenceValue = leave;
        lobbyData.FindProperty("joinCodeInput").objectReferenceValue = code;
        lobbyData.FindProperty("statusText").objectReferenceValue = status;
        lobbyData.ApplyModifiedPropertiesWithoutUndo();

        onlineRoot.SetActive(false);

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(selector.gameObject.scene);
        Selection.activeGameObject = panel;

        Say(
            "Co-op",
            "Built CoopPanel (top right of the class select screen): Solo / Local / Online, " +
            "Host, Join, code box, Leave and a status line. Every piece is a GameObject in the hierarchy.\n\n" +
            "Local turns player 2's hero on (the old Co-op checkbox is hidden; the panel drives it). " +
            "Online says it needs a network package until one is added.\n\n" +
            "Restyle / move it as you like and save the scene.",
            "OK");
    }

    private static void BuildReadyLabel()
    {
        RoundManager rounds = Object.FindFirstObjectByType<RoundManager>(FindObjectsInactive.Include);
        NextRoundButtonManager nextButton = Object.FindFirstObjectByType<NextRoundButtonManager>(FindObjectsInactive.Include);

        if (rounds == null || nextButton == null)
        {
            Say("Co-op", "Open GameScene first (needs RoundManager and the Next Round button).", "OK");
            return;
        }

        SerializedObject data = new SerializedObject(rounds);

        if (data.FindProperty("readyLabel").objectReferenceValue != null)
        {
            Say("Co-op", "RoundManager already has a Ready Label.", "OK");
            return;
        }

        Transform parent = nextButton.transform.parent != null ? nextButton.transform.parent : nextButton.transform;
        TMP_Text anyText = nextButton.GetComponentInChildren<TMP_Text>(true);

        TMP_Text label = Label(parent, "CoopReadyLabel", "Player 2: press Next Round",
            anyText != null ? anyText.font : null, 26, Vector2.zero, new Vector2(420f, 40f));

        RectTransform rect = (RectTransform)label.transform;
        RectTransform buttonRect = nextButton.transform as RectTransform;

        if (buttonRect != null && parent != nextButton.transform)
        {
            rect.anchorMin = buttonRect.anchorMin;
            rect.anchorMax = buttonRect.anchorMax;
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = buttonRect.anchoredPosition + new Vector2(0f, buttonRect.sizeDelta.y * 0.5f + 10f);
        }

        label.gameObject.SetActive(false);

        Undo.RecordObject(rounds, "Wire ready label");
        data.FindProperty("readyLabel").objectReferenceValue = label;
        data.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(rounds.gameObject.scene);
        Selection.activeGameObject = label.gameObject;
    }

    private static GameObject NewUi(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(go, name);
        go.transform.SetParent(parent, false);
        return go;
    }

    private static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static TMP_Text Label(Transform parent, string name, string text, TMP_FontAsset font, float size, Vector2 position, Vector2 box)
    {
        GameObject go = NewUi(name, parent);
        TextMeshProUGUI label = go.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = size;
        label.alignment = TextAlignmentOptions.Center;

        if (font != null)
            label.font = font;

        Place((RectTransform)go.transform, position, box);
        return label;
    }

    private static Button NewButton(Transform parent, string name, string text, TMP_FontAsset font, Vector2 position, Vector2 size)
    {
        GameObject go = NewUi(name, parent);
        Image image = go.AddComponent<Image>();
        image.color = Color.white;
        Button button = go.AddComponent<Button>();
        button.targetGraphic = image;
        Place((RectTransform)go.transform, position, size);

        TMP_Text label = Label(go.transform, "Text", text, font, 24, Vector2.zero, size);
        label.color = Color.black;
        Stretch((RectTransform)label.transform);

        return button;
    }
    private static void BuildRewardLabel()
    {
        UpgradeChoiceUI choice = Object.FindFirstObjectByType<UpgradeChoiceUI>(FindObjectsInactive.Include);

        if (choice == null)
        {
            Say("Co-op", "Open GameScene first (needs UpgradeChoiceUI).", "OK");
            return;
        }

        SerializedObject data = new SerializedObject(choice);

        if (data.FindProperty("playerLabel").objectReferenceValue != null)
        {
            Say("Co-op", "UpgradeChoiceUI already has a player label.", "OK");
            return;
        }

        GameObject canvas = data.FindProperty("upgradeCanvas").objectReferenceValue as GameObject;

        if (canvas == null)
        {
            Say("Co-op", "UpgradeChoiceUI has no Upgrade Canvas.", "OK");
            return;
        }

        GameObject labelObject = new GameObject("CoopPlayerLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
        Undo.RegisterCreatedObjectUndo(labelObject, "Reward player label");
        labelObject.transform.SetParent(canvas.transform, false);

        RectTransform rect = (RectTransform)labelObject.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -40f);
        rect.sizeDelta = new Vector2(600f, 70f);

        TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
        label.text = "Player 1 picks";
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = 42;

        TMP_Text anyText = canvas.GetComponentInChildren<TMP_Text>(true);

        if (anyText != null && anyText != label)
            label.font = anyText.font;

        labelObject.SetActive(false);

        Undo.RecordObject(choice, "Wire reward label");
        data.FindProperty("playerLabel").objectReferenceValue = label;
        data.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(choice.gameObject.scene);
        Selection.activeGameObject = labelObject;
    }

    private static Transform CopyUi(Transform source, RectTransform parent, string name)
    {
        GameObject copy = Object.Instantiate(source.gameObject, parent);
        Undo.RegisterCreatedObjectUndo(copy, name);
        copy.name = name;

        // Same place on screen as the original, then moved right.
        RectTransform rect = (RectTransform)copy.transform;
        rect.position = source.position;
        rect.anchoredPosition += new Vector2(UiOffsetX, 0f);

        return copy.transform;
    }

    private static GameObject CopyWorld(GameObject source, Transform parent, string name)
    {
        if (source == null)
            return null;

        GameObject copy = Object.Instantiate(source, parent);
        Undo.RegisterCreatedObjectUndo(copy, name);
        copy.name = name;
        copy.transform.position = source.transform.position + new Vector3(WorldOffsetX, 0f, 0f);
        copy.transform.rotation = source.transform.rotation;
        copy.transform.localScale = source.transform.lossyScale;

        return copy;
    }

    private static void Retarget(UnityEvent unityEvent, Object from, Object to)
    {
        for (int i = unityEvent.GetPersistentEventCount() - 1; i >= 0; i--)
        {
            if (unityEvent.GetPersistentTarget(i) != from)
                continue;

            string method = unityEvent.GetPersistentMethodName(i);

            if (method == nameof(squadsetter.onNextButtonPressed))
                UnityEventTools.RegisterVoidPersistentListener(unityEvent, i, ((squadsetter)to).onNextButtonPressed);
            else if (method == nameof(squadsetter.onPrevButtonPressed))
                UnityEventTools.RegisterVoidPersistentListener(unityEvent, i, ((squadsetter)to).onPrevButtonPressed);
            else
                UnityEventTools.UnregisterPersistentListener(unityEvent, i);
        }
    }
}
