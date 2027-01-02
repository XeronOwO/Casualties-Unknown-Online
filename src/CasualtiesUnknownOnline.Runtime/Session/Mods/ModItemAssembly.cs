using System;
using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.Session.Mods;

/// <summary>
/// Only a container and contents created together inside one synchronous mod callback
/// can arrive as a single carried tree. A loose bag or an interrupted assembly still
/// publishes each original placement. An existing item never loses its move event.
/// </summary>
internal sealed class ModItemAssembly : IDisposable
{
	[ThreadStatic] private static ModItemAssembly? _current;
	private readonly ModItemAssembly? _outer;
	private HashSet<object>? _created;
	private Dictionary<object, List<Action>>? _placements;
	private Action? _registerInventory;
	private HashSet<object>? _carried;

	internal ModItemAssembly()
	{
		_outer = _current;
		_current = this;
	}

	internal static ModItemAssembly? Current => _current;

	internal void Created(object item) => (_created ??= []).Add(item);

	internal bool Stage(object container, object item, Action reportPlacement)
	{
		if (_created == null || !_created.Contains(container) || !_created.Remove(item))
		{
			return false;
		}

		_placements ??= [];
		if (!_placements.TryGetValue(container, out var list))
		{
			_placements.Add(container, list = []);
		}
		list.Add(reportPlacement);
		return true;
	}

	internal bool HasContents(object container) => _placements?.ContainsKey(container) == true;

	internal void Carried(object container, Action? registerInventory = null)
	{
		if (_placements?.Remove(container) == true)
		{
			_created?.Remove(container);
			if (registerInventory != null)
			{
				(_carried ??= []).Add(container);
				_registerInventory ??= registerInventory;
			}
		}
	}

	internal void BeforeEdit(object container)
	{
		if (_carried?.Contains(container) == true)
		{
			RegisterCarried();
		}
	}

	internal void Flush(object container)
	{
		BeforeEdit(container);
		if (_placements != null && _placements.Remove(container, out var list))
		{
			_created?.Remove(container);
			Publish(list);
		}
	}

	private void RegisterCarried()
	{
		var register = _registerInventory;
		_registerInventory = null;
		_carried?.Clear();
		register?.Invoke();
	}

	private static void Publish(List<Action> list)
	{
		foreach (var report in list)
		{
			report();
		}
	}

	public void Dispose()
	{
		_current = _outer;
		// Announce the guest's complete carried set once, before the next command.
		// An inventory statement can introduce new ids. A container edit cannot.
		try
		{
			RegisterCarried();
		}
		finally
		{
			if (_placements != null)
			{
				foreach (var list in _placements.Values)
				{
					Publish(list);
				}
				_placements.Clear();
			}
		}
	}
}
