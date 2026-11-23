namespace Winnow.Core.Items;

public sealed class InvalidItemTransitionException(string message) : InvalidOperationException(message);
