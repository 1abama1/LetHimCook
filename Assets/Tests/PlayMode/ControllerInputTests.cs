using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

public partial class DemoSceneTests
{
    [UnityTest]
    public IEnumerator OpenNotebookUpdatesHintsWhenTheActiveDeviceChanges()
    {
        var previous = InputSystem.settings;
        var settings = Object.Instantiate(previous);
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
        InputSystem.settings = settings;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        var mouse = InputSystem.AddDevice<Mouse>();
        var pad = InputSystem.AddDevice<Gamepad>();
        try
        {
            yield return EnterCampaign();
            yield return ReachService();

            var player = (Component)Find("PlayerController");
            var input = player.GetComponent<PlayerInput>();
            Assert.That(input.neverAutoSwitchControlSchemes, Is.False);
            const string keyboardScheme = "Keyboard&Mouse";
            input.SwitchCurrentControlScheme(keyboardScheme, keyboard, mouse);

            var notebook = (Component)Find("RecipeBookUI");
            bool Shows(string cue) => notebook.GetComponentsInChildren<TMP_Text>()
                .Any(label => label.text.Contains(cue));

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.R));
            yield return WaitUntil(() => Time.timeScale == 0f && Shows("RECIPE BOOK") && Shows("ESC  Close"),
                "R opens the notebook with keyboard hints");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());

            InputSystem.QueueStateEvent(pad, new GamepadState { rightStick = Vector2.down });
            yield return WaitUntil(() => input.currentControlScheme == "Gamepad" && Shows("B  Close"),
                "Using the controller switches the open notebook to gamepad hints");
            Assert.That(Shows("RECIPE BOOK"), Is.True);
            Assert.That(Time.timeScale, Is.Zero);
            InputSystem.QueueStateEvent(pad, new GamepadState());

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            yield return WaitUntil(() => input.currentControlScheme == keyboardScheme && Shows("ESC  Close"),
                "Returning to the keyboard restores its hints without reopening the notebook");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
            yield return WaitUntil(() => Time.timeScale == 1f && !Shows("RECIPE BOOK"),
                "Esc closes the notebook and restores gameplay");
        }
        finally
        {
            InputSystem.RemoveDevice(pad);
            InputSystem.RemoveDevice(mouse);
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings = previous;
            Object.Destroy(settings);
        }
    }
}
