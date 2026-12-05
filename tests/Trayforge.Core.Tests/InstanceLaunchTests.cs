using Trayforge.Core.Shell;

namespace Trayforge.Core.Tests;

public class InstanceLaunchTests
{
    [Fact]
    public void A_second_launch_signals_the_running_instance_to_open_settings()
    {
        var channel = new InMemorySignalChannel();
        var opens = 0;

        using var running = new InstanceLaunch(channel.Open);
        Assert.Equal(0, channel.SignalCount);
        Assert.True(running.Claim(() => true));
        Assert.True(running.IsPrimary);
        Assert.Equal(0, channel.SignalCount);
        running.WhenSignaled(() => opens++);

        var second = new InstanceLaunch(channel.Open);
        Assert.False(second.Claim(() => false));
        Assert.False(second.IsPrimary);
        second.Dispose();
        second.Dispose();

        Assert.Equal(1, channel.SignalCount);
        Assert.Equal(1, opens);

        using var third = new InstanceLaunch(channel.Open);
        Assert.False(third.Claim(() => false));
        Assert.Equal(2, channel.SignalCount);
        Assert.Equal(2, opens);
    }

    [Fact]
    public void A_signal_during_startup_opens_settings_when_listening_starts()
    {
        var channel = new InMemorySignalChannel();
        using var running = new InstanceLaunch(channel.Open);
        Assert.True(running.Claim(() => true));

        using (var second = new InstanceLaunch(channel.Open))
        {
            Assert.False(second.Claim(() => false));
        }

        using (var third = new InstanceLaunch(channel.Open))
        {
            Assert.False(third.Claim(() => false));
        }

        Assert.Equal(2, channel.SignalCount);
        var opens = 0;
        running.WhenSignaled(() => opens++);
        Assert.Equal(1, opens);
        Assert.True(running.IsPrimary);
    }

    [Fact]
    public void After_the_running_instance_exits_a_signal_does_not_open_settings()
    {
        var channel = new InMemorySignalChannel();
        var opens = 0;
        var running = new InstanceLaunch(channel.Open);
        Assert.True(running.Claim(() => true));
        running.WhenSignaled(() => opens++);
        running.Dispose();
        running.Dispose();
        Assert.False(running.IsPrimary);
        Assert.Throws<ObjectDisposedException>(() => running.WhenSignaled(() => opens++));

        using var second = new InstanceLaunch(channel.Open);
        Assert.False(second.Claim(() => false));
        Assert.Equal(1, channel.SignalCount);
        Assert.Equal(0, opens);
    }

    [Fact]
    public void The_signal_is_opened_before_the_per_session_mutex_is_acquired()
    {
        var channel = new InMemorySignalChannel();
        using var launch = new InstanceLaunch(channel.Open);
        var calls = 0;

        var claimed = launch.Claim(() =>
        {
            calls++;
            Assert.True(channel.OpenCount > 0);
            return true;
        });

        Assert.True(claimed);
        Assert.Equal(1, calls);
        Assert.Equal(0, channel.SignalCount);
    }

    [Fact]
    public void Only_the_running_instance_listens_for_a_second_launch()
    {
        var channel = new InMemorySignalChannel();
        using var second = new InstanceLaunch(channel.Open);
        Assert.False(second.Claim(() => false));
        Assert.Throws<InvalidOperationException>(() => second.WhenSignaled(() => { }));

        using var running = new InstanceLaunch(channel.Open);
        Assert.Throws<InvalidOperationException>(() => running.WhenSignaled(() => { }));
        Assert.True(running.Claim(() => true));
        Assert.Throws<InvalidOperationException>(() => running.Claim(() => true));
    }

    /// <summary>
    /// Stands in for the per-session event. Two <see cref="InstanceLaunch"/> objects
    /// share one channel, which is the second process the test does not start.
    /// </summary>
    private sealed class InMemorySignalChannel
    {
        private readonly object _gate = new();
        private Action? _listener;
        private object? _listenerOwner;
        private bool _pending;
        private int _openCount;
        private int _signalCount;

        public int OpenCount
        {
            get
            {
                lock (_gate)
                {
                    return _openCount;
                }
            }
        }

        public int SignalCount
        {
            get
            {
                lock (_gate)
                {
                    return _signalCount;
                }
            }
        }

        public IInstanceSignal Open()
        {
            lock (_gate)
            {
                _openCount++;
            }

            return new Handle(this);
        }

        private void Listen(object owner, Action onSignaled)
        {
            bool deliver;
            lock (_gate)
            {
                if (_listener is not null)
                {
                    throw new InvalidOperationException("A listener is already registered.");
                }

                _listener = onSignaled;
                _listenerOwner = owner;
                deliver = _pending;
                _pending = false;
            }

            if (deliver)
            {
                onSignaled();
            }
        }

        private void Signal()
        {
            Action? listener;
            lock (_gate)
            {
                _signalCount++;
                listener = _listener;
                if (listener is null)
                {
                    _pending = true;
                    return;
                }
            }

            listener();
        }

        private void Close(object owner)
        {
            lock (_gate)
            {
                if (ReferenceEquals(_listenerOwner, owner))
                {
                    _listener = null;
                    _listenerOwner = null;
                }

                _openCount--;
                if (_openCount == 0)
                {
                    _listener = null;
                    _listenerOwner = null;
                    _pending = false;
                }
            }
        }

        private sealed class Handle : IInstanceSignal
        {
            private readonly InMemorySignalChannel _channel;
            private bool _disposed;

            public Handle(InMemorySignalChannel channel) => _channel = channel;

            public void Listen(Action onSignaled)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                ArgumentNullException.ThrowIfNull(onSignaled);
                _channel.Listen(this, onSignaled);
            }

            public void Signal()
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                _channel.Signal();
            }

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _channel.Close(this);
            }
        }
    }
}
