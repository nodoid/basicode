namespace BasiCode4.Cli;

public static class Program
{
    public static int Main(string[] args) =>
        CliApp.Run(
            args,
            Console.In,
            Console.Out,
            Console.Error,
            Console.OpenStandardInput(),
            Console.OpenStandardOutput());
}
