using System.Collections.Generic;
using UnityEngine;

namespace CommonUI.Samples
{
    /// <summary>任务奖励的种类，发放时按这个走。</summary>
    public enum TaskRewardKind
    {
        Coin = 0,
        Ticket = 1,
        Stamina = 2,
    }

    /// <summary>任务奖励的一格：图标 + 数量。图标由窗口的图标表提供，换皮不动数据。</summary>
    public sealed class TaskReward
    {
        public TaskRewardKind kind;
        public int amount;
        public Sprite icon;
    }

    /// <summary>任务列表的一行数据。换成真实任务系统时，只要保持这几个字段即可。</summary>
    public sealed class TaskEntry
    {
        public string title;
        public string desc;
        public int progress;
        public int goal;
        public bool claimed;

        /// <summary>「前往」要打开的窗口 key；留空则只提示。</summary>
        public string goToWindow;

        /// <summary>奖励格，行预制体里最多摆 4 个，多的截断。</summary>
        public readonly List<TaskReward> rewards = new List<TaskReward>();

        public bool ReachGoal
        {
            get { return progress >= goal; }
        }

        /// <summary>可以领 = 达标且没领过。</summary>
        public bool CanClaim
        {
            get { return ReachGoal && !claimed; }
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

    /// <summary>图鉴的一格数据。category 是一级分类，和窗口上的页签一一对应。</summary>
    public sealed class GalleryEntry
    {
        public string name;
        public string desc;
        public string category;
        public bool unlocked;
        public Sprite icon;
    }

    /// <summary>
    /// 示例数据源。真实项目里把这三个 Fill 换成读接口 / 读存档即可，
    /// 窗口只认这几个数据结构，不关心数据从哪来。
    /// </summary>
    public static class SampleData
    {
        public static void FillTasks(List<TaskEntry> into, Sprite[] icons)
        {
            into.Clear();

            into.Add(Task("完成 5 局摸鱼", "今天累计开 5 局", 0, 5, icons, 100, 1, 2));
            into.Add(Task("每日签到", "打开游戏即算签到", 1, 1, icons, 50, 0, 5));
            into.Add(Task("分享给好友", "分享 1 次给好友", 0, 1, icons, 60, 2, 0));
            into.Add(Task("看视频领奖励", "累计观看 3 次激励视频", 2, 3, icons, 0, 2, 3));
            into.Add(Task("转一次幸运转盘", "每天免费 5 次", 0, 1, icons, 30, 1, 2, "LuckyWheelWindow"));
            into.Add(Task("添加到桌面", "把游戏放到手机桌面", 0, 1, icons, 80, 1, 5));

            // 签到那条演示「已领取」状态
            into[1].claimed = true;
        }

        /// <summary>
        /// 建一条任务。icons 的下标就是 <see cref="TaskRewardKind"/>：0 金币 / 1 兑换票 / 2 体力；
        /// 数量传 0 就不生成那一格，所以列表里能同时看到 1~3 个奖励格的排法。
        /// </summary>
        private static TaskEntry Task(string title, string desc, int progress, int goal, Sprite[] icons,
            int coin, int ticket, int stamina, string goToWindow = null)
        {
            TaskEntry entry = new TaskEntry
            {
                title = title,
                desc = desc,
                progress = progress,
                goal = goal,
                goToWindow = goToWindow,
            };

            if (coin > 0) entry.rewards.Add(Reward(icons, TaskRewardKind.Coin, coin));
            if (ticket > 0) entry.rewards.Add(Reward(icons, TaskRewardKind.Ticket, ticket));
            if (stamina > 0) entry.rewards.Add(Reward(icons, TaskRewardKind.Stamina, stamina));
            return entry;
        }

        private static TaskReward Reward(Sprite[] icons, TaskRewardKind kind, int amount)
        {
            int index = (int)kind;
            return new TaskReward
            {
                kind = kind,
                amount = amount,
                icon = icons != null && index < icons.Length ? icons[index] : null,
            };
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

        /// <summary>图鉴：名称 / 分类写死，图标表由图鉴窗口自己持有（换皮不用改数据）。</summary>
        public static void FillGallery(List<GalleryEntry> into, Sprite[] icons)
        {
            into.Clear();

            string[] names =
            {
                "草鱼", "鲤鱼", "鲫鱼", "泥鳅", "黄鳝",
                "带鱼", "黄花鱼", "鲳鱼", "小黄鱼",
                "鲟鱼", "娃娃鱼",
                "中华鲟",
            };
            string[] category =
            {
                "淡水", "淡水", "淡水", "淡水", "淡水",
                "海产", "海产", "海产", "海产",
                "稀有", "稀有",
                "传说",
            };

            for (int i = 0; i < names.Length; i++)
            {
                Sprite icon = icons != null && icons.Length > 0 ? icons[i % icons.Length] : null;
                // 每个分类先开两头，其余锁着，方便看两种状态。
                bool unlocked = i == 0 || i == 1 || i == 5 || i == 9;
                into.Add(new GalleryEntry
                {
                    name = unlocked ? names[i] : "？？？",
                    category = category[i],
                    desc = unlocked ? "已收录：" + names[i] : "还没钓到，继续努力",
                    unlocked = unlocked,
                    icon = icon,
                });
            }
        }
    }
}
