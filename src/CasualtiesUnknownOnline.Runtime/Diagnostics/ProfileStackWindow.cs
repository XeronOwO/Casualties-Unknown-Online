using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace CasualtiesUnknownOnline.Runtime.Diagnostics;

/// <summary>
/// Unity's Mono can abort inside GetStackTraces during generation. Finish an
/// in-flight walk before the scene changes, leave counters running and wait
/// for a complete stable frame before walking managed threads again.
/// </summary>
internal sealed class ProfileStackWindow
{
	private readonly object _walk = new();
	private bool _previousStable;
	private volatile bool _open;

	internal void Pause()
	{
		_previousStable = false;
		if (!_open)
		{
			return;
		}

		lock (_walk)
		{
			_open = false;
		}
	}

	internal void ObserveFrame(bool stable)
	{
		if (!stable)
		{
			Pause();
			return;
		}
		_open = _previousStable;
		_previousStable = true;
	}

	internal Dictionary<Thread, StackTrace>? Capture(Func<Dictionary<Thread, StackTrace>> capture)
	{
		lock (_walk)
		{
			return _open ? capture() : null;
		}
	}
}
