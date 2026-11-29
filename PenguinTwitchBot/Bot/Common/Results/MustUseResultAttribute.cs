namespace PenguinTwitchBot.Bot.Common.Results;

/// <summary>
/// Marks a result type whose return values must be inspected, returned, or explicitly discarded (<c>_ = ...</c>).
/// Enforced at compile time by analyzer <c>PTB0001</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Struct | AttributeTargets.Class, Inherited = false)]
public sealed class MustUseResultAttribute : Attribute;
