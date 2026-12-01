using System;

public static class AdeRewardEvents
{
    public static event Action SidebarRewardClaimed;
    public static event Action FeedRewardClaimed;

    internal static void NotifySidebarRewardClaimed()
    {
        SidebarRewardClaimed?.Invoke();
    }

    internal static void NotifyFeedRewardClaimed()
    {
        FeedRewardClaimed?.Invoke();
    }
}
