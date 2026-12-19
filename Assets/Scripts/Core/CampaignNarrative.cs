using System;
using UnityEngine;

[Serializable]
public class CampaignStoryEvent
{
    public int day;
    public string eventId;
    public string title;
    [TextArea(2, 5)] public string body;
    public float paranoia;

    public string alternateOnFlag;
    [TextArea(2, 5)] public string alternateBody;

    public string morningEventId;
    public string morningTitle;
    [TextArea(2, 5)] public string morningBody;
}

[CreateAssetMenu(menuName = "Let Him Cook/Campaign Narrative")]
public class CampaignNarrative : ScriptableObject
{
    public CampaignStoryEvent[] events = Array.Empty<CampaignStoryEvent>();

    [TextArea(2, 5)] public string settlement;
    [TextArea(2, 5)] public string paidEnding;
    [TextArea(2, 5)] public string unpaidEnding;

    public CampaignStoryEvent FindEvent(int day) =>
        events == null ? null : Array.Find(events, entry => entry?.day == day);
}
