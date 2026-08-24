using GCode.RetractionAnalyzer.Cli;

using CancellationTokenSource cancellation = new();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellation.Cancel();
};

return await new CliApplication().RunAsync(
    args,
    Console.OpenStandardOutput(),
    Console.OpenStandardError(),
    cancellation.Token);
