using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace ITAssetManager.Wpf.Utils
{
    /// <summary>
    /// 高性能批量装载集合：通过在批量载入数据时抑制循环 Add 引发的数百次 CollectionChanged 事件，
    /// 改为在装载完成后触发单次 Reset 事件，避免 WPF DataGrid 执行数百次高开销的布局测量与视觉树重排。
    /// </summary>
    public class ObservableRangeCollection<T> : ObservableCollection<T>
    {
        private bool _suppressNotification;

        public ObservableRangeCollection() { }

        public ObservableRangeCollection(IEnumerable<T> collection) : base(collection) { }

        /// <summary>
        /// 一键原子替换全量数据：抑制中间单条插入通知，装载完毕后触发单次 Reset 通知。
        /// 先快照防自引用/延迟 LINQ 枚举在 Clear 后被清空，并严格执行 CheckReentrancy。
        /// </summary>
        public void ReplaceAll(IEnumerable<T> collection)
        {
            if (collection == null) throw new ArgumentNullException(nameof(collection));
            CheckReentrancy();

            // 若传入自身或基于自身的延迟 LINQ 序列，先物化快照避免 Clear() 清空源数据
            IReadOnlyList<T> snapshot = ReferenceEquals(collection, this) || collection is not IList<T>
                ? new List<T>(collection)
                : (IReadOnlyList<T>)collection;

            _suppressNotification = true;
            try
            {
                if (Items is List<T> list)
                {
                    list.Clear();
                    if (list.Capacity < snapshot.Count)
                    {
                        list.Capacity = snapshot.Count;
                    }
                    list.AddRange(snapshot);
                }
                else
                {
                    Items.Clear();
                    foreach (var item in snapshot)
                    {
                        Items.Add(item);
                    }
                }
            }
            finally
            {
                _suppressNotification = false;
            }

            OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
            OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
            OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
        }

        /// <summary>批量追加数据并仅触发一次 Reset 通知</summary>
        public void AddRange(IEnumerable<T> collection)
        {
            if (collection == null) throw new ArgumentNullException(nameof(collection));
            CheckReentrancy();

            IReadOnlyList<T> snapshot = ReferenceEquals(collection, this) || collection is not IList<T>
                ? new List<T>(collection)
                : (IReadOnlyList<T>)collection;
            if (snapshot.Count == 0) return;

            _suppressNotification = true;
            try
            {
                if (Items is List<T> list)
                {
                    if (list.Capacity < list.Count + snapshot.Count)
                    {
                        list.Capacity = list.Count + snapshot.Count;
                    }
                    list.AddRange(snapshot);
                }
                else
                {
                    foreach (var item in snapshot) Items.Add(item);
                }
            }
            finally
            {
                _suppressNotification = false;
            }

            OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
            OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
            OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
        }

        protected override void OnCollectionChanged(NotifyCollectionChangedEventArgs e)
        {
            if (!_suppressNotification)
            {
                base.OnCollectionChanged(e);
            }
        }

        protected override void OnPropertyChanged(PropertyChangedEventArgs e)
        {
            if (!_suppressNotification)
            {
                base.OnPropertyChanged(e);
            }
        }
    }
}
