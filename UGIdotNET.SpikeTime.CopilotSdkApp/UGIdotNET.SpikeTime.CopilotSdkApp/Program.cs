using GitHub.Copilot;
using GitHub.Copilot.Rpc;

Console.WriteLine("Hello, Copilot SDK!");

await using var client = new CopilotClient();
await using var session = await client.CreateSessionAsync(new SessionConfig
{
    Model = "gpt-5.6-luna",
    OnPermissionRequest = PermissionHandler.ApproveAll,
    Streaming = true,
});

session.On<SessionEvent>(evt =>
{
    if (evt is AssistantMessageDeltaEvent delta)
    {
        Console.Write(delta.Data.DeltaContent);
    }
    
    if (evt is SessionIdleEvent idle)
    {
        Console.WriteLine();
    }
});

await session.SendAndWaitAsync(new MessageOptions
{
    Prompt = "Raccontami una barzelletta su un programmatore che non era capace a scrivere il codice senza l'utilizzo dell'IA",
});