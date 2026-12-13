namespace helluvia01.Content.Pets.Familiar;

internal static class FamiliarManulSpeech
{
    internal static bool Signature(FamiliarSpeech speech)=>speech is FamiliarSpeech.Hurt or FamiliarSpeech.Sleep or FamiliarSpeech.Grumble or FamiliarSpeech.ManulGreeting or FamiliarSpeech.ManulBored or FamiliarSpeech.ManulHome or FamiliarSpeech.ManulSorting or FamiliarSpeech.ManulWake;
}
