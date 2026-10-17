namespace TruckParts.Domain;

/// <summary>
/// Mots arabes des documents imprimés (usage commercial algérien) : titres, colonnes, totaux, phrases. Le gérant peut
/// toujours changer un texte dans l'éditeur de modèles ; ceci ne sert qu'aux modèles de départ et aux variables « _ar ».
/// </summary>
public static class Arabe
{
    private static readonly Dictionary<string, string> Titres = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Facture"] = "فاتورة",
        ["Ticket"] = "وصل صندوق",
        ["Devis"] = "فاتورة تقديرية",
        ["Facture proforma"] = "فاتورة شكلية",
        ["Proforma"] = "فاتورة شكلية",
        ["Bon de livraison"] = "وصل تسليم",
        ["Facture d'avoir"] = "فاتورة إرجاع",
        ["Avoir"] = "فاتورة إرجاع",
        ["Retour de consigne"] = "وصل إرجاع الكفالة",
        ["Bon de commande client"] = "وصل طلبية",
        ["Facture d'acompte"] = "فاتورة تسبيق",
        ["Relevé de compte"] = "كشف حساب",
        ["Bon de commande"] = "سند طلب",
        ["Bon de commande fournisseur"] = "سند طلب",
        ["Bon de réception"] = "وصل استلام",
        ["Facture fournisseur"] = "فاتورة المورد",
        ["Retour fournisseur"] = "وصل إرجاع للمورد",
        ["Bon de sortie"] = "وصل خروج",
        ["Bon de transfert"] = "وصل تحويل",
        ["Certificat de garantie"] = "شهادة ضمان",
        ["Lettre de relance"] = "رسالة تذكير",
    };

    /// <summary>Titre arabe d'un document d'après son titre français (vide si inconnu).</summary>
    public static string TitreDocument(string? titreFrancais) =>
        titreFrancais is not null && Titres.TryGetValue(titreFrancais.Trim(), out var t) ? t : "";

    // Colonnes et totaux des modèles bilingues.
    public const string Code = "الرمز";
    public const string Designation = "التعيين";
    public const string Reference = "المرجع";
    public const string Quantite = "الكمية";
    public const string Prix = "سعر الوحدة";
    public const string Remise = "التخفيض";
    public const string Montant = "المبلغ";
    public const string Emplacement = "الموقع";
    public const string Total = "المجموع";
    public const string Consigne = "الكفالة";
    public const string Acomptes = "التسبيقات";
    public const string NetAPayer = "الصافي للدفع";
    public const string DejaPaye = "المدفوع";
    public const string Reste = "الباقي";
    public const string Client = "الزبون";
    public const string Fournisseur = "المورد";
    public const string References = "المراجع";
    public const string Date = "التاريخ";
    public const string Numero = "رقم";
    public const string Page = "صفحة";
    public const string SignatureMagasin = "المحل (الختم والإمضاء)";
    public const string SignatureClient = "الزبون";
    public const string RecuPar = "استلمه (الاسم، التاريخ، الإمضاء)";

    /// <summary>« Arrêtée la présente facture à la somme de » en arabe, selon le document.</summary>
    public static string PhraseLettres(string titreFrancais) => TitreDocument(titreFrancais) switch
    {
        "فاتورة" => "أوقفت هذه الفاتورة عند مبلغ",
        "فاتورة شكلية" => "أوقفت هذه الفاتورة الشكلية عند مبلغ",
        "فاتورة تقديرية" => "أوقفت هذه الفاتورة التقديرية عند مبلغ",
        "فاتورة إرجاع" => "أوقفت فاتورة الإرجاع هذه عند مبلغ",
        "فاتورة تسبيق" => "أوقفت فاتورة التسبيق هذه عند مبلغ",
        "وصل تسليم" => "أوقف وصل التسليم هذا عند مبلغ",
        "وصل طلبية" => "أوقف وصل الطلبية هذا عند مبلغ",
        _ => "أوقف هذا المستند عند مبلغ",
    };

    /// <summary>Vrai si le texte contient des lettres arabes.</summary>
    public static bool ContientArabe(string? texte) => texte is not null && texte.Any(c => c is >= '؀' and <= 'ۿ' or >= 'ݐ' and <= 'ݿ');
}
