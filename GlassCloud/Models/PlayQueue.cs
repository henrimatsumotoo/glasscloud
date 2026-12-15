using System.Collections.ObjectModel;

namespace GlassCloud.Models;

public enum RepeatMode
{
    Off,
    All,
    One
}

/// <summary>
/// Fila própria do app. Guarda a ordem, a faixa atual, o histórico do shuffle e o repeat.
/// Não conhece o widget nem a interface, para poder ser testada isoladamente.
/// </summary>
public sealed class PlayQueue
{
    private readonly ObservableCollection<Track> _items;
    private readonly Random _random;
    private readonly List<int> _shuffleOrder = new();
    private int _shuffleCursor;
    private bool _shuffle;

    public PlayQueue(ObservableCollection<Track>? items = null, Random? random = null)
    {
        _items = items ?? new ObservableCollection<Track>();
        _random = random ?? Random.Shared;
    }

    public ObservableCollection<Track> Items => _items;

    public RepeatMode Repeat { get; set; } = RepeatMode.Off;

    public bool Shuffle
    {
        get => _shuffle;
        set
        {
            if (_shuffle == value)
            {
                return;
            }

            _shuffle = value;
            if (value)
            {
                RebuildShuffle();
            }
            else
            {
                _shuffleOrder.Clear();
                _shuffleCursor = 0;
            }
        }
    }

    public int CurrentIndex { get; private set; } = -1;

    public Track? Current =>
        CurrentIndex >= 0 && CurrentIndex < _items.Count ? _items[CurrentIndex] : null;

    public bool IsEmpty => _items.Count == 0;

    public int Add(Track track)
    {
        _items.Add(track);
        if (_shuffle)
        {
            RebuildShuffle();
        }

        return _items.Count - 1;
    }

    public bool RemoveAt(int index)
    {
        if (index < 0 || index >= _items.Count)
        {
            return false;
        }

        _items.RemoveAt(index);
        if (_items.Count == 0)
        {
            CurrentIndex = -1;
            _shuffleOrder.Clear();
            _shuffleCursor = 0;
            return true;
        }

        if (index < CurrentIndex)
        {
            CurrentIndex--;
        }
        else if (index == CurrentIndex)
        {
            CurrentIndex = Math.Min(CurrentIndex, _items.Count - 1);
        }

        if (_shuffle)
        {
            RebuildShuffle();
        }

        return true;
    }

    public bool Move(int from, int to)
    {
        if (from < 0 || from >= _items.Count || to < 0 || to >= _items.Count || from == to)
        {
            return false;
        }

        var current = Current;
        _items.Move(from, to);
        if (current is not null)
        {
            CurrentIndex = _items.IndexOf(current);
        }

        if (_shuffle)
        {
            RebuildShuffle();
        }

        return true;
    }

    public void Clear()
    {
        _items.Clear();
        CurrentIndex = -1;
        _shuffleOrder.Clear();
        _shuffleCursor = 0;
    }

    public Track? Select(int index)
    {
        if (index < 0 || index >= _items.Count)
        {
            return null;
        }

        CurrentIndex = index;
        if (_shuffle)
        {
            RebuildShuffle();
        }

        return Current;
    }

    /// <summary>Próxima faixa; <paramref name="fromFinish"/> ativa o repeat-one.</summary>
    public Track? Next(bool fromFinish = false)
    {
        if (_items.Count == 0)
        {
            return null;
        }

        if (Repeat == RepeatMode.One && fromFinish && Current is not null)
        {
            return Current;
        }

        if (_shuffle)
        {
            if (_shuffleOrder.Count != _items.Count)
            {
                RebuildShuffle();
            }

            if (_shuffleCursor + 1 < _shuffleOrder.Count)
            {
                _shuffleCursor++;
            }
            else if (Repeat == RepeatMode.All)
            {
                if (_items.Count == 1)
                {
                    _shuffleCursor = 0;
                    return Current;
                }

                // Não repete a faixa atual logo depois de dar a volta.
                BuildShuffleOrder(CurrentIndex, includeAnchor: false);
                _shuffleCursor = 0;
            }
            else
            {
                return null;
            }

            CurrentIndex = _shuffleOrder[_shuffleCursor];
            return Current;
        }

        var next = CurrentIndex < 0 ? 0 : CurrentIndex + 1;
        if (next >= _items.Count)
        {
            if (Repeat != RepeatMode.All)
            {
                return null;
            }

            next = 0;
        }

        CurrentIndex = next;
        return Current;
    }

    public Track? Previous()
    {
        if (_items.Count == 0)
        {
            return null;
        }

        if (_shuffle && _shuffleOrder.Count == _items.Count)
        {
            if (_shuffleCursor > 0)
            {
                _shuffleCursor--;
                CurrentIndex = _shuffleOrder[_shuffleCursor];
                return Current;
            }

            if (Repeat == RepeatMode.All)
            {
                _shuffleCursor = _shuffleOrder.Count - 1;
                CurrentIndex = _shuffleOrder[_shuffleCursor];
                return Current;
            }

            return null;
        }

        var previous = CurrentIndex <= 0 ? -1 : CurrentIndex - 1;
        if (previous < 0)
        {
            if (Repeat != RepeatMode.All)
            {
                return null;
            }

            previous = _items.Count - 1;
        }

        CurrentIndex = previous;
        return Current;
    }

    private void RebuildShuffle()
    {
        if (_items.Count == 0)
        {
            _shuffleOrder.Clear();
            _shuffleCursor = 0;
            return;
        }

        var anchor = CurrentIndex >= 0 && CurrentIndex < _items.Count ? CurrentIndex : 0;
        CurrentIndex = anchor;
        BuildShuffleOrder(anchor, includeAnchor: true);
    }

    private void BuildShuffleOrder(int anchor, bool includeAnchor)
    {
        _shuffleOrder.Clear();
        var rest = Enumerable.Range(0, _items.Count).Where(index => index != anchor).ToList();
        for (var index = rest.Count - 1; index > 0; index--)
        {
            var swap = _random.Next(index + 1);
            (rest[index], rest[swap]) = (rest[swap], rest[index]);
        }

        if (includeAnchor)
        {
            _shuffleOrder.Add(anchor);
        }

        _shuffleOrder.AddRange(rest);
        _shuffleCursor = 0;
    }
}
