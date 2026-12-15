using System;
using System.Collections.Generic;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.ModTool;

internal sealed class Diagnostics : ILoggerProvider
{
	internal List<string> Messages { get; } = [];
	public ILogger CreateLogger(string categoryName) => new Sink(categoryName, Messages);
	public void Dispose() { }

	private sealed class Sink(string category, List<string> messages) : ILogger
	{
		public IDisposable BeginScope<TState>(TState state) => null!;
		public bool IsEnabled(LogLevel level) => level >= LogLevel.Warning;

		public void Log<TState>(LogLevel level, EventId id, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
		{
			if (IsEnabled(level))
			{
				var message = $"{level} {category}: {formatter(state, exception)}";
				messages.Add(exception == null ? message : $"{message} ({exception.GetBaseException().Message})");
			}
		}
	}
}
