using UnityEngine;
using UnityEngine.Events;
using System.Collections;
using System.Collections.Generic;

public class DialogueSystem : MonoBehaviour
{
    public static DialogueSystem Instance { get; private set; }

    public List<DialogueAsset> dialogueAssets = new List<DialogueAsset>();
    public float autoAdvanceDelay = 0.1f;

    public UnityEvent<DialogueLine> onLineStart;
    public UnityEvent<List<DialogueChoice>>   onShowChoices;
    public UnityEvent                       onDialogueEnd;

    private DialogueNode     _currentNode;
    private int              _currentLineIndex;
    private MonoBehaviour    _currentNPC;
    private PlayerController _currentPlayer;
    private bool             _isActive;

    public bool IsActive => _isActive;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    public void StartDialogue(string nodeId, MonoBehaviour npc, PlayerController player)
    {
        if (_isActive || ModalPause.IsPaused) return;
        DialogueNode node = FindNode(nodeId);
        if (node == null)
        {
            NotificationManager.Instance?.ShowCustom("There is nothing more to say.", Color.white);
            return;
        }

        _isActive         = true;
        ModalPause.Acquire(this);
        _currentNPC       = npc;
        _currentPlayer    = player;

        if (_currentPlayer != null) _currentPlayer.SetDialogueLock(true);

        PlayNode(node);
    }

    public void ShowDynamicDialogue(string title, string text, Sprite portrait = null)
    {
        if (_isActive || ModalPause.IsPaused) return;
        ModalPause.Acquire(this);
        DialogueNode node = new DialogueNode();
        node.id = "dynamic";
        
        DialogueLine line = new DialogueLine();
        line.speakerName = title;
        line.text = text;
        line.portrait = portrait;
        node.lines.Add(line);

        DialogueChoice choice = new DialogueChoice();
        choice.buttonLabel = "Continue";
        choice.nextDialogueId = ""; // Закроет диалог
        node.choices.Add(choice);

        _isActive = true;
        if (_currentPlayer == null) _currentPlayer = FindFirstObjectByType<PlayerController>();
        if (_currentPlayer != null) _currentPlayer.SetDialogueLock(true);
        _currentNPC = null;

        PlayNode(node);
    }

    void PlayNode(DialogueNode node)
    {
        _currentNode      = node;
        _currentLineIndex = 0;
        ShowCurrentLine();
    }

    void ShowCurrentLine()
    {
        if (_currentLineIndex >= _currentNode.lines.Count) { ProceedToChoices(); return; }

        DialogueLine line = _currentNode.lines[_currentLineIndex];
        onLineStart?.Invoke(line);

        if (_currentNode.autoAdvance)
            StartCoroutine(AutoAdvance(line.voiceClip != null ? line.voiceClip.length : 2f));
    }

    IEnumerator AutoAdvance(float delay)
    {
        yield return new WaitForSecondsRealtime(delay + autoAdvanceDelay);
        AdvanceLine();
    }

    public void AdvanceLine()
    {
        if (!_isActive || _currentNode == null) return;
        StopAllCoroutines();
        _currentLineIndex++;
        if (_currentLineIndex < _currentNode.lines.Count)
            ShowCurrentLine();
        else
            ProceedToChoices();
    }

    private readonly List<DialogueChoice> _validChoices = new List<DialogueChoice>();

    void ProceedToChoices()
    {
        UpdateValidChoices();

        if (_validChoices.Count == 0)
        {
            EndDialogue();
            return;
        }

        onShowChoices?.Invoke(_validChoices);
    }

    private void UpdateValidChoices()
    {
        _validChoices.Clear();
        if (_currentNode?.choices != null)
        {
            for (int i = 0; i < _currentNode.choices.Count; i++)
            {
                var c = _currentNode.choices[i];
                if (c != null && !string.IsNullOrWhiteSpace(c.buttonLabel))
                    _validChoices.Add(c);
            }
        }
    }

    public void SelectChoice(int index)
    {
        Debug.Log($"[DialogueSystem] SelectChoice({index}) called.");
        if (_currentNode == null) 
        {
            Debug.Log("[DialogueSystem] Current node is null! Ignoring.");
            return;
        }

        if (index < 0 || index >= _validChoices.Count) 
        { 
            Debug.Log($"[DialogueSystem] Valid choices is null or index {index} out of bounds. Ending dialogue.");
            EndDialogue(); 
            return; 
        }

        DialogueChoice choice = _validChoices[index];
        Debug.Log($"[DialogueSystem] Choice selected: {choice.buttonLabel}, NextNode: {choice.nextDialogueId}");

        if (!string.IsNullOrEmpty(choice.callbackMethod) && _currentNPC != null)
        {
            Debug.Log($"[DialogueSystem] Calling callback: {choice.callbackMethod}");
            _currentNPC.SendMessage(choice.callbackMethod, SendMessageOptions.DontRequireReceiver);
        }

        if (!string.IsNullOrEmpty(choice.nextDialogueId))
        {
            DialogueNode next = FindNode(choice.nextDialogueId);
            if (next != null) 
            { 
                Debug.Log($"[DialogueSystem] Proceeding to node: {next.id}");
                PlayNode(next); 
                return; 
            }
            else
            {
                Debug.Log($"[DialogueSystem] Next node {choice.nextDialogueId} not found!");
            }
        }

        Debug.Log("[DialogueSystem] No next node. Ending dialogue.");
        EndDialogue();
    }

    public void CloseDialogue() => EndDialogue();

    void EndDialogue()
    {
        if (!_isActive) return;
        StopAllCoroutines();
        ModalPause.Release(this);
        _isActive = false;
        if (_currentPlayer != null) _currentPlayer.SetDialogueLock(false);
        _currentPlayer = null;
        _currentNPC  = null;
        _currentNode = null;
        _validChoices.Clear();
        onDialogueEnd?.Invoke();
    }

    void OnDestroy()
    {
        ModalPause.Release(this);
        if (Instance == this) Instance = null;
    }

    DialogueNode FindNode(string id)
    {
        foreach (var asset in dialogueAssets)
        {
            DialogueNode node = asset != null ? asset.GetNode(id) : null;
            if (node != null) return node;
        }

        // --- Диагностика: сообщает точно что не найдено ---
        if (dialogueAssets.Count == 0)
        {
            Debug.LogWarning("[DialogueSystem] Нет ни одного DialogueAsset в списке! " +
                             "Добавьте ассет в инспекторе объекта DialogueSystem.");
        }
        else
        {
            var allIds = new System.Text.StringBuilder();
            foreach (var asset in dialogueAssets)
                foreach (var node in asset != null ? asset.nodes : new List<DialogueNode>())
                    allIds.Append(node.id).Append(", ");

            Debug.LogWarning($"[DialogueSystem] Узел с ID \"{id}\" не найден! " +
                             $"Доступные ID: [{allIds}]");
        }
        return null;
    }
}
