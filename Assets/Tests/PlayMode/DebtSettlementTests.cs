using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

public partial class DemoSceneTests
{
    [UnityTest]
    public IEnumerator AffordableDebtCanBeRefusedWithoutLosingCash()
    {
        yield return EnterCampaign(standard: true);

        // Seed the last shift to exercise the optional choice in isolation.
        var manager = Manager;
        Call(manager, "DebugSetDay", 7);
        Assert.That(Read(manager, "Day"), Is.EqualTo(7));
        yield return ReachService();
        int debt = (int)Read(Find("StoryManager"), "totalDebt");
        Call(Economy, "EarnMoney", debt + 100);

        Call(manager, "AdvancePhase");
        yield return WaitUntil(() => State == "DaySummary" && ButtonNamed("Summary Continue") != null,
            "Day 7 summary");
        var summary = ButtonNamed("Summary Continue");
        yield return WaitUntil(() => TopButtonAt(summary) == summary,
            "The day summary receives pointer clicks");
        Click(summary);

        yield return WaitUntil(() => State == "DebtSettlement" && ButtonNamed("Alternate") != null,
            "Settlement offers a choice when the player can pay", 20f);
        int cash = (int)Read(Economy, "Money");
        Assert.That(cash, Is.GreaterThanOrEqualTo(debt));
        Assert.That(ButtonNamed("Continue").GetComponentInChildren<TMP_Text>().text, Is.EqualTo($"Pay ${debt:N0}"));
        var refuse = ButtonNamed("Alternate");
        Assert.That(refuse.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("Refuse"));
        yield return WaitUntil(() => TopButtonAt(refuse) == refuse,
            "Refuse receives pointer clicks after the settlement opens");
        Click(refuse);

        yield return WaitUntil(() => State == "Ending" && ButtonNamed("Btn_PLAY AGAIN") != null,
            "Unpaid ending", 20f);
        var restart = ButtonNamed("Btn_PLAY AGAIN");
        yield return WaitUntil(() => EventSystem.current.currentSelectedGameObject == restart.gameObject,
            "Play Again receives focus");
        Assert.That(restart.GetComponentInParent<Canvas>().GetComponentsInChildren<TMP_Text>()
            .Select(label => label.text), Does.Contain("DEBT UNPAID"));
        Assert.That(Read(Economy, "DebtSettled"), Is.False);
        Assert.That(Read(Economy, "Money"), Is.EqualTo(cash));
        yield return WaitUntil(() => TopButtonAt(restart) == restart,
            "Play Again receives pointer clicks");
        Click(restart);

        yield return WaitUntil(() => Manager != null && State == "Prologue" && ButtonNamed("Continue") != null,
            "Play Again starts a fresh prologue", 25f);
        Assert.That(Read(Manager, "Day"), Is.EqualTo(1));
        Assert.That(Read(Economy, "Money"), Is.EqualTo(100));
        Assert.That(Read(Economy, "DebtSettled"), Is.False);
    }
}
