using System.Collections.ObjectModel;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml.Data;
using Windows.Foundation;

namespace BackOffice.Helpers;

public sealed class IncrementalLoadingCollection<T> : ObservableCollection<T>, ISupportIncrementalLoading
{
    private readonly Func<int, int, CancellationToken, Task<(IReadOnlyList<T> Items, bool HasMore)>> _fetchPageAsync;
    private readonly int _pageSize;
    private int _currentPage = 1;
    private bool _hasMoreItems = true;
    private bool _isLoading;

    public bool HasMoreItems => _hasMoreItems;

    public IncrementalLoadingCollection(
        Func<int, int, Task<(IReadOnlyList<T> Items, bool HasMore)>> fetchPageAsync,
        int pageSize = 25)
        : this((page, size, _) => fetchPageAsync(page, size), pageSize)
    {
    }

    public IncrementalLoadingCollection(
        Func<int, int, CancellationToken, Task<(IReadOnlyList<T> Items, bool HasMore)>> fetchPageAsync,
        int pageSize = 25)
    {
        _fetchPageAsync = fetchPageAsync;
        _pageSize = pageSize;
    }

    public IAsyncOperation<LoadMoreItemsResult> LoadMoreItemsAsync(uint count)
    {
        return AsyncInfo.Run(async ct =>
        {
            if (_isLoading || !_hasMoreItems || ct.IsCancellationRequested)
                return new LoadMoreItemsResult { Count = 0 };

            _isLoading = true;
            try
            {
                var (items, hasMore) = await _fetchPageAsync(_currentPage, _pageSize, ct);
                if (ct.IsCancellationRequested)
                    return new LoadMoreItemsResult { Count = 0 };
                foreach (var item in items)
                    Add(item);

                _hasMoreItems = hasMore && items.Count > 0;
                if (items.Count > 0)
                    _currentPage++;

                return new LoadMoreItemsResult { Count = (uint)items.Count };
            }
            finally
            {
                _isLoading = false;
            }
        });
    }
}

