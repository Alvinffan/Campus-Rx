namespace CampusRx.Characters
{
    /// <summary>Wardrobe slots. Hat / Glasses / Hand / Back may be empty.</summary>
    public enum OutfitSlot { Hair, Top, Bottom, Shoes, Hat, Glasses, Hand, Back }

    /// <summary>Shape variant of an outfit item (meaning depends on the slot).</summary>
    public enum OutfitStyle
    {
        // Hair
        HairShort = 0, HairLong = 1, HairBun = 2, HairBuzz = 3, HairMessy = 4, HairCurly = 5, HairStraightLong = 6, HairBob = 7, HairPonytail = 8, HairMiddlePart = 9,
        // Top
        TopTee = 10, TopHoodie = 11, TopLongSleeve = 12, TopLabCoat = 13, TopShirtCollar = 14, TopCardigan = 15,
        TopDress = 16, TopSweater = 17, TopJacket = 18, TopApron = 19, TopBigTee = 40,
        TopStreetJacket = 41, TopStriped = 42, TopSuit = 43, TopGown = 44, TopGraduationGown = 45, TopJersey = 46, TopOnesie = 47,
        // Bottom
        BottomTrousers = 20, BottomShorts = 21, BottomSkirt = 22, BottomLongSkirt = 23, BottomOveralls = 24,
        // Shoes
        ShoesSneakers = 30, ShoesSlippers = 31, ShoesFlats = 32,
        // Hat
        HatCap = 50, HatHelmet = 51, HatGoggles = 52, HatHairClip = 53, HatHeadphones = 54, HatCapBack = 55, HatHeadband = 56, HatNightcap = 57, HatHairFlower = 58, HatMortarboard = 59, HatBowTop = 90, HatDragonHood = 94,
        // Glasses
        GlassesRound = 60, GlassesHalfMoon = 61, GlassesGogglesNeck = 62, GlassesSun = 63,
        // Hand
        HandBook = 70, HandRiceBowl = 71, HandPointer = 72, HandClipboard = 73, HandKeys = 74, HandSheetMusic = 75, HandFlask = 76, HandMilkTea = 77, HandFlowers = 78, HandBag = 79, HandPillow = 91, HandDiploma = 92, HandCamera = 93, HandBasketball = 95,
        // Back
        BackBackpack = 80, BackDeliveryBox = 81,
    }

    /// <summary>Face drawing (eyes / brows / mouth), one per character mood.</summary>
    public enum FaceStyle { Smile = 0, Happy = 1, Studious = 2, Sleepy = 3, Stern = 4, Strict = 5, Calm = 6, Cheerful = 7, Neutral = 8 }
}
