namespace ITAssetManager.Wpf.Utils
{
    /// <summary>
    /// 中文文本相似度计算（用于知识库"相似历史工单推荐"）。
    /// 中文没有空格分词，采用 字符二元组(bigram) + Jaccard 系数 的轻量方案：
    /// 把文本拆成相邻两字对组成的集合，两个集合的交集/并集即为相似度。
    /// </summary>
    public static class TextSimilarity
    {
        /// <summary>两个文本的 bigram Jaccard 相似度（0~1）</summary>
        public static double BigramSimilarity(string? a, string? b)
        {
            HashSet<string> setA = Bigrams(a ?? "");
            HashSet<string> setB = Bigrams(b ?? "");
            if (setA.Count == 0 || setB.Count == 0) return 0;

            int intersection = 0;
            foreach (string x in setA)
            {
                if (setB.Contains(x)) intersection++;
            }
            int union = setA.Count + setB.Count - intersection;
            return union == 0 ? 0 : (double)intersection / union;
        }

        private static HashSet<string> Bigrams(string text)
        {
            HashSet<string> set = new();
            string t = text.Trim();
            if (t.Length == 0) return set;
            if (t.Length == 1)
            {
                set.Add(t);
                return set;
            }
            for (int i = 0; i < t.Length - 1; i++)
            {
                set.Add(t.Substring(i, 2));
            }
            return set;
        }
    }
}
