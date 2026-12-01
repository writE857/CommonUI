using System.Collections.Generic;
using UnityEngine;

namespace CommonUI.Samples
{
    /// <summary>任务列表的一行数据。换成真实任务系统时，只要保持这几个字段即可。</summary>
    public sealed class TaskEntry
    {
        public string title;
        public string desc;
        public int progress;
        public int goal;
        public int coinReward;
        public int ticketReward;
        public bool claimed;

        public bool ReachGoal
        {
            get { return progress >= goal; }
        }

        /// <summary>可以领 = 达标且没领过。</summary>
        public bool CanClaim
        {
            get { return ReachGoal && !claimed; }
        }

        /// <summary>已经拿到奖励（领过，或本来就不需要领）。进度条用。</summary>
        public bool Finished
        {
            get { return claimed; }
        }

        /// <summary>进度条填充比例 0~1。</summary>
        public float Ratio
        {
            get { return goal <= 0 ? 0f : Mathf.Clamp01(progress / (float)goal); }
        }
    }

    /// <summary>排行榜的一行数据。</summary>
    public sealed class RankEntry
    {
        public int rank;
        public string name;
        public int score;

        /// <summary>是不是自己（高亮 + 底部「我的排名」用）。</summary>
        public bool isSelf;
    }

    /// <summary>图鉴的一格数据。</summary>
    public sealed class GalleryEntry
    {
        public string name;
        public string desc;
        public bool unlocked;
        public Sprite icon;
    }

    /// <summary>
    /// 示例数据源。真实项目里把这三个 Fill 换成读接口 / 读存档即可，
    /// 窗口只认这几个数据结构，不关心数据从哪来。
    /// </summary>
    public static class SampleData
    {
        public static void FillTasks(List<TaskEntry> into)
        {
            into.Clear();
            into.Add(new TaskEntry { title = "完成 5 局摸鱼", desc = "今天累计开 5 局", progress = 0, goal = 5, coinReward = 100, ticketReward = 5 });
            into.Add(new TaskEntry { title = "每日签到", desc = "打开游戏即算签到", progress = 1, goal = 1, coinReward = 50, ticketReward = 0, claimed = true });
            into.Add(new TaskEntry { title = "分享给好友", desc = "分享 1 次给好友", progress = 0, goal = 1, coinReward = 60, ticketReward = 1 });
            into.Add(new TaskEntry { title = "看视频领奖励", desc = "累计观看 3 次激励视频", progress = 2, goal = 3, coinReward = 0, ticketReward = 2 });
            into.Add(new TaskEntry { title = "转一次幸运转盘", desc = "每天免费 5 次", progress = 1, goal = 1, coinReward = 30, ticketReward = 0 });
            into.Add(new TaskEntry { title = "添加到桌面", desc = "把游戏放到手机桌面", progress = 0, goal = 1, coinReward = 80, ticketReward = 1 });
        }

        public static void FillRanks(List<RankEntry> into)
        {
            into.Clear();
            string[] names =
            {
                "钓鱼佬阿强", "一条鲤鱼", "塘主本主", "摸鱼小分队", "空军司令",
                "老张的鱼竿", "夜钓不归", "三分钟热度", "只为兑换票", "你就是我",
            };
            int[] scores = { 9820, 8710, 7930, 6540, 6120, 5470, 4980, 4210, 3660, 3120 };

            for (int i = 0; i < names.Length; i++)
            {
                into.Add(new RankEntry
                {
                    rank = i + 1,
                    name = names[i],
                    score = scores[i],
                    isSelf = i == 6,
                });
            }
        }

        /// <summary>图鉴：名称写死，图标表由图鉴窗口自己持有（换皮不用改数据）。</summary>
        public static void FillGallery(List<GalleryEntry> into, Sprite[] icons)
        {
            into.Clear();
            string[] names = { "草鱼", "鲤鱼", "鲫鱼", "泥鳅", "黄鳝", "螃蟹", "河虾", "田螺", "桂鱼", "鲢鱼", "黑鱼", "娃娃鱼" };

            for (int i = 0; i < names.Length; i++)
            {
                Sprite icon = icons != null && icons.Length > 0 ? icons[i % icons.Length] : null;
                // 前 4 个当作已解锁，其余锁着，方便看两种状态。
                bool unlocked = i < 4;
                into.Add(new GalleryEntry
                {
                    name = unlocked ? names[i] : "？？？",
                    desc = unlocked ? "已收录：" + names[i] : "还没钓到，继续努力",
                    unlocked = unlocked,
                    icon = icon,
                });
            }
        }
    }
}
