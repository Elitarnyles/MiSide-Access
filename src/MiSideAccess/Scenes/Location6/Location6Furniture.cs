#if FULL
using MiSideAccess.Scenes.House;
using UnityEngine;

namespace MiSideAccess.Scenes.Location6;

internal static class Location6Furniture
{
    internal const string Table = "furn.location6";

    private const string B = HouseNormal.H + "Basement/";

    public static IReadOnlyList<(string Path, string Room)> Roots { get; } = new List<(string, string)>
    {
        (HouseNormal.H + "Basement", "dol"),
    };

    public static readonly IReadOnlyList<FurnitureDef> All = new List<FurnitureDef>
    {
        F("klatka", "Cage", "Klatka", "klatka", "Klatka z metalowych prętów pod schodami; drzwiczki z kłódką od strony piwnicy.", parts: new[] { "Drain" }),
        F("schody", "BasementStairs", "Schody", "schody", "Strome drewniane schody między piwnicą a drzwiami na górze.", room: "schody", parts: new[] { "LadderCube", "BasementClothes6", "Wires 1" },
            min: new Vector3(10.6f, -3.0f, -15.3f), max: new Vector3(12.0f, 0.2f, -9.4f)),
        F("stelaz", "Addone Stelashi Basement", "Wysoki stelaż z półkami", "stelaż", "Wysoki metalowy stelaż z półkami pod ścianą."),
        F("kanapa", "CornerSofaBasic", "Kanapa narożna", "kanapa", "Turkusowa narożna kanapa, stara i wytarta, pod ścianą."),
        F("kociol", "Boiler", "Kocioł", "kocioł", "Biały kocioł grzewczy; z przodu szara skrzynka z zielonym wyświetlaczem.", parts: new[] { "Distributor 2" }),
        F("sejf", "Safe", "Sejf", "sejf", "Sejf w ścianie z klawiaturą i małym wyświetlaczem.", parts: new[] { "Distributor 1" }),
        F("automat", "GameMachine", "Automat do gier", "automat do gier", "Stary automat do gier z ekranem i przyciskami.", parts: new[] { "BasementCarpet4", "ToolCase", "BasementMicrowave" }),
        F("stolik", "RoundTable", "Okrągły stolik", "stolik", "Stoją na nim puszki, skrzynka i baterie; obok krzesło.", parts: new[] { "WoodenBox2 1", "Cans2", "Batteries", "Techcards 1" }),
        F("krzeslo", "Bedroom MUChair", "Krzesło", "krzesło", "Zwykłe krzesło przy okrągłym stoliku."),
        F("siedzisko", "LivingRoomSeatTumb", "Siedzisko", "siedzisko", "Niskie, miękkie siedzisko bez oparcia."),
        F("konsole", "Console Y", "Konsole do gier", "konsole", "Kilka konsol do gier i kaset na kartonie przy kanapie.",
            parts: new[] { "Console B", "Console G", "Cartridge 1", "Cartridge 2", "Cartridge 3", "Cartridge 4" },
            min: new Vector3(15.6f, -3.0f, -16.6f), max: new Vector3(16.7f, -2.2f, -15.7f), sight: true),
        F("kacik_kamera", "Camera", "Kamera na statywie", "kamera", "Kącik z kamerą na statywie, lampami studyjnymi i zasłonami.",
            parts: new[] { "Softbox 1", "Softbox 2", "Softbox 3", "Softbox 4", "CameraDisplay", "WareCamera", "BasementCurtainsBaseF", "BasementCurtainsBaseL", "BasementCurtainsBaseR", "Isolation", "BasementLongLamp 5", "BasementCarpet3", "RoomCamera" }),
        F("taboret", "Stool", "Taboret", "taboret", "Taboret w kąciku z kamerą."),
        F("regal_schody", "StandShelves 1", "Regał przy schodach", "regał przy schodach", "Regał zastawiony skrzynkami, kartonami, słoikami i puszkami.",
            parts: new[] { "WoodenBox1 3", "WoodenBox1 4", "WoodenBox2 2", "WoodenBox2 3", "WoodenBox3 1", "WoodenBox3 2", "CardboardBox1 1", "CardboardBox1 6", "Cans", "Banks 1", "BasementClothes2", "BasementClothes4" }),
        F("regal_monitor", "StandShelves 2", "Regał ze starym monitorem", "regał z monitorem", "Regał z kartonami i koszem; na półce stary monitor.",
            parts: new[] { "Monitor 12", "MonitorsBatteries 4", "WoodenBox3 3", "KitchenBusketBox", "Techcards 2", "CardboardBox1 5" }),
        F("regal_narzedzia", "StandShelves 3", "Regał z narzędziami", "regał z narzędziami", "Regał w rogu; skrzynka z narzędziami, słoiki i kartony.",
            parts: new[] { "ToolBox", "Banks 2", "WoodenBox3 5", "WoodenBox3 6", "CardboardBox1 9" }),
        F("regal_metal", "BasementShelvesScaff Open", "Metalowy regał", "metalowy regał", "Otwarty metalowy regał z puszkami; obok na podłodze stary monitor.",
            parts: new[] { "Cans3", "Monitor 11" }),
        F("regal_kat", "BasementShelvesScaff Close", "Regał w kącie", "regał w kącie", "Wysoki regał w kącie piwnicy; na górnej półce leży szkielet. Obok wiadro z mopem, łopata i pajęczyny.",
            parts: new[] { "Skeleton", "Bucket", "Mop", "Shovel 2", "WebCil", "BasementClothes3" }),
        F("polki", "BasementWallShelves", "Półki na ścianie", "półki", "Półki na ścianie; wisi na nich piła łańcuchowa.", parts: new[] { "Chainsaw", "WebWall" }, sight: true),
        F("kartony_klatka", "CardboardBox2", "Kartony obok klatki", "kartony obok klatki", "Dwa kartony przy klatce.", parts: new[] { "CardboardBox1 7", "FloorRubbish 2" }, yield: new[] { "Act/Console" }),
        F("kartony", "CardboardBox2 2", "Stos kartonów", "stos kartonów", "Kartony ustawione jeden na drugim.", parts: new[] { "CardboardBox2 3", "CardboardBox2 4", "CardboardBox2 6", "CardboardBox1 3", "CardboardBox3 6", "BasementCarpet5" }),
        F("skrzynie", "WoodenBox1 2", "Drewniane skrzynie", "skrzynie", "Dwie drewniane skrzynie, jedna na drugiej.", parts: new[] { "WoodenBox1 1", "WoodenBox3 4", "BasementClothes5", "Wires 3" }),
        F("skrzynka_schody", "WoodenBox2 4", "Drewniana skrzynka pod schodami", "skrzynka", "Mała drewniana skrzynka pod schodami."),
        F("beczka", "Barrel", "Beczka", "beczka", "Niebieska metalowa beczka."),
        F("kanister_kociol", "Canister 2", "Kanister przy kotle", "kanister", "Kanister na podłodze przy kotle."),
        F("kanister_gasnica", "Canister 1", "Kanister przy gaśnicy", "kanister", "Kanister na podłodze; obok ubrania.", parts: new[] { "BasementClothes1" }),
        F("gasnica", "Extinguisher", "Gaśnica", "gaśnica", "Czerwona gaśnica pod ścianą."),
        F("drabina", "Stepladder", "Drabina rozkładana", "drabina", "Rozkładana drabina przy ścianie.", parts: new[] { "CardboardBox1 8" }),
        F("lopata", "Shovel 1", "Łopata", "łopata", "Łopata oparta przy schodach."),
        F("worek_schody", "TrashBag 1", "Worek na śmieci przy schodach", "worek", "Czarny worek na śmieci."),
        F("worek_kanapa", "TrashBag 2", "Worek na śmieci przy kanapie", "worek", "Czarny worek na śmieci."),
        F("skrzynka_kociol", "BasementFusebox 1", "Skrzynka elektryczna przy kotle", "skrzynka elektryczna", "Skrzynka elektryczna na ścianie, z kablami.", parts: new[] { "Basement Wires 1" }),
        F("skrzynka_kamera", "BasementFusebox2", "Skrzynka elektryczna przy kąciku z kamerą", "skrzynka elektryczna", "Skrzynka elektryczna na ścianie."),
        F("skrzynka_gasnica", "BasementFusebox 2", "Skrzynka elektryczna przy gaśnicy", "skrzynka elektryczna", "Skrzynka elektryczna na ścianie."),
        F("rury", "BasementTubes", "Rury pod sufitem", "rury", "Grube rury biegną pod sufitem.", parts: new[] { "Hangers", "Wires 2" }),
        F("wentylacja", "BasementVents", "Kratka wentylacyjna z wiatrakiem", "kratka wentylacyjna", "W ścianie kratka; za nią obraca się wiatrak.", sight: true),
    };

    private static FurnitureDef F(string id, string path, string name, string shortName, string describe, string room = "dol",
        string[] parts = null, Vector3? min = null, Vector3? max = null, bool sight = false, string[] yield = null) => new FurnitureDef
    {
        Id = room + "." + id,
        Room = room,
        Path = B + path,
        Parts = (parts ?? Array.Empty<string>()).Select(p => B + p).ToArray(),
        Name = name,
        Short = shortName,
        Describe = describe,
        Min = min,
        Max = max,
        NeedsSight = sight,
        YieldTo = yield ?? Array.Empty<string>(),
    }.Texts(Table);
}
#endif
