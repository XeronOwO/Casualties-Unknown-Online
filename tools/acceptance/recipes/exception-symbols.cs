// recipe: exception-symbols
// args: none
// returns: ok, error
// One caught exception through the game's actual logger factory. No world or player state is needed.
((System.Func<string>)(() => {
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	if (services == null) { return "{\"ok\":false,\"error\":\"no-services\"}"; }
	var value = System.Type.GetType("CasualtiesUnknownOnline.Abstractions.ModValue, CasualtiesUnknownOnline.Abstractions", true);
	var logging = System.Reflection.Assembly.Load("Microsoft.Extensions.Logging.Abstractions");
	var factoryType = logging.GetType("Microsoft.Extensions.Logging.ILoggerFactory", true);
	var factory = services.GetService(factoryType);
	var logger = factoryType.GetMethod("CreateLogger").Invoke(factory, new object[] { "Acceptance.Symbols" });
	try
	{
		var map = value.GetMethod("Map");
		var field = map.GetParameters()[0].ParameterType.GetElementType();
		map.Invoke(null, new object[] { System.Array.CreateInstance(field, 1) });
	}
	catch (System.Reflection.TargetInvocationException ex)
	{
		if (!(ex.InnerException is System.ArgumentException) || ((System.ArgumentException)ex.InnerException).ParamName != "fields") { throw; }
		var warn = logging.GetType("Microsoft.Extensions.Logging.LoggerExtensions", true).GetMethod("LogWarning",
			new System.Type[] { logging.GetType("Microsoft.Extensions.Logging.ILogger", true), typeof(System.Exception), typeof(string), typeof(object[]) });
		warn.Invoke(null, new object[] { logger, ex.InnerException, "Expected invalid field", new object[0] });
		return "{\"ok\":true}";
	}
	return "{\"ok\":false,\"error\":\"accepted-invalid-field\"}";
}))()
