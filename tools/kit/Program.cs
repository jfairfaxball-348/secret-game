using SecretGame.Kit;

// Developer kit. Each verb prints plain text and returns a meaningful exit code.
if (args.Length == 0)
{
    Console.WriteLine("verbs: state | stage | bench | lab | lands | walk | tinker | practice | slope | spar | swatch | display-off");
    return 2;
}
string[] rest = args[1..];
return args[0] switch
{
    "state" => MachineState.Print(),
    "stage" => Stage.Run(rest),
    "interrupt" => Interrupt.Run(rest),
    "match" => Matching.Run(rest),
    "bench" => Bench.Run(rest),
    "lab" => Lab.Run(rest),
    "lands" => Atlas.Run(rest),
    "walk" => Walk.Run(rest),
    "tinker" => Tinkering.Run(rest),
    "spar" => Sparring.Run(rest),
    "practice" => Years.Run(rest),
    "slope" => Channels.Run(rest),
    "sounding" => Soundings.Run(rest),
    "orbits" => Orbits.Run(rest),
    "turn" => Turns.Run(rest),
    "banks" => Banks.Run(rest),
    "strand" => Strands.Run(rest),
    "choir" => Choirs.Run(rest),
    "away" => Gaps.Run(rest),
    "swatch" => SwatchPicture.Save(rest),
    "display-off" => MachineState.TurnDisplayOff(),
    _ => Unknown(args[0]),
};

static int Unknown(string verb)
{
    Console.Error.WriteLine($"Unknown verb: {verb}");
    return 2;
}
