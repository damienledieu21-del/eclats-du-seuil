using System.Collections.Generic;
using System.Linq;

namespace EdS.Tools.Saves
{
    /// <summary>
    /// V3.25.1 (« La lettre de trente ans », docs/PLAN_MARIAGE.md) : trois lieux d'essai. « lettre » : à la guilde, devant Aubin, la quête à
    /// prendre (procès de Mâchefer fini, premier contrat fait, aveu de Dame Brunehilde entendu). « lettre-elle » et « lettre-lui » : à l'auberge,
    /// devant le capitaine à table (midi ou soir ; ici le soir), à la dernière étape : la lettre donnée d'abord à Dame Brunehilde (elle fait la demande) ou
    /// d'abord au capitaine (il la refait), pour voir les deux scènes sans attendre la nuit puis le repas. Outil seulement.
    /// </summary>
    public static partial class EssaiSave
    {
        public const string LetterPlace = "lettre", LetterHerPlace = "lettre-elle", LetterHimPlace = "lettre-lui";
        public const string LetterQuest = "quest.v325.lettre_de_trente_ans", LetterLastStep = "demande";

        /// <summary>Places d'Aubin à la réserve et du capitaine à sa table (données de <c>story.json</c>, vérifiées par les tests).</summary>
        public const double AubinX = -4.5, AubinZ = 2.8, CaptainTableX = -3.5, CaptainTableZ = -3.2;

        /// <summary>« lettre » : 19 h 30, Dame Brunehilde au coin du feu, une heure avant la chope du capitaine ; les deux autres : 20 h 52, la chope, Dame Brunehilde déjà à la porte de l'auberge (V3.25.4).</summary>
        public const int LetterMinute = 19 * 60 + 30, LetterEveningMinute = 20 * 60 + 52;

        /// <summary>Ce que la quête suppose connu, avec le verdict du procès.</summary>
        private static IReadOnlyList<string> LetterFacts(params string[] more) =>
            Verdict("exil").Concat(new[] { "fact.ch1.contrat.berenger", "fact.ch1.maitresse.berenger" }).Concat(more).ToList();

        internal static IEnumerable<EssaiPlace> LetterPlaces() => new[]
        {
            new EssaiPlace(LetterPlace, "zone.guilde", "salle_commune",
                "à la Maison de la Guilde, devant Aubin, l'intendant, à 19 h 30 : il propose « La lettre de trente ans » ; Dame Brunehilde est au coin du feu, dans la même salle ; "
                + "le capitaine est à son poste près du gué, et à l'auberge de 12 h 30 à 14 h et de 20 h 30 à 21 h 30",
                new EssaiTarget("Aubin, l'intendant", AubinX, AubinZ, 3), Minute: LetterMinute, AlsoDone: new[] { ProcesQuest }, AlsoFacts: LetterFacts()),
            new EssaiPlace(LetterHerPlace, "zone.auberge", "coin_du_feu",
                "à l'auberge, devant le capitaine et sa chope, à 20 h 52, Dame Brunehilde à la porte : dernière étape de « La lettre de trente ans », lettre donnée d'abord à Dame Brunehilde : c'est elle qui fait la demande",
                new EssaiTarget("capitaine Bérenger (à table)", CaptainTableX, CaptainTableZ, 3), Minute: LetterEveningMinute, ActiveQuest: LetterQuest, ActiveStep: LetterLastStep,
                AlsoDone: new[] { ProcesQuest }, AlsoFacts: LetterFacts("fact.v325.brunehilde.d_abord")),
            new EssaiPlace(LetterHimPlace, "zone.auberge", "coin_du_feu",
                "à l'auberge, devant le capitaine et sa chope, à 20 h 52, Dame Brunehilde à la porte : dernière étape de « La lettre de trente ans », lettre donnée d'abord au capitaine : c'est lui qui refait sa demande",
                new EssaiTarget("capitaine Bérenger (à table)", CaptainTableX, CaptainTableZ, 3), Minute: LetterEveningMinute, ActiveQuest: LetterQuest, ActiveStep: LetterLastStep,
                AlsoDone: new[] { ProcesQuest }, AlsoFacts: LetterFacts("fact.v325.capitaine.d_abord")),
        };
    }
}
