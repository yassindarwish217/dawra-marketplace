using System.Data;
using Microsoft.Data.SqlClient;
using static Marketplace.Database;
using static Marketplace.Flow;
using static Marketplace.Html;

namespace Marketplace;

// Photos that partners add for their dishes and their store.
internal static class Photos
{
    // The page script makes every photo a small JPEG before it is sent, so a real one is far below this.
    private const int Largest = 3 * 1024 * 1024;

    public static void Map(WebApplication app) => app.MapGet("/images/uploads/{id:int}", async (int id, HttpContext context, Database db) =>
    {
        var photo = (await db.QueryAsync("SELECT content FROM dbo.Photo WHERE photo_id = @id", context.RequestAborted, Int("@id", id))).SingleOrDefault();
        if (photo?["content"] is not byte[] content) return Results.NotFound();
        // A new photo gets a new number, so browsers may keep this one.
        context.Response.Headers.CacheControl = "public, max-age=604800";
        return Results.Bytes(content, "image/jpeg");
    });

    // The photo with a camera button on it. The script shows the chosen photo there before anything is saved.
    public static string Picker(string photo, string shape, int width, int height) =>
        $"<label class='picker {shape}'>{photo}<span class='pick'>{Icon("camera")}{(photo.Contains("no-photo.svg") ? "<span class='add'>Add a photo</span>" : "")}<span>Change photo</span></span>" +
        $"<input type='file' name='photo' accept='image/*' data-width='{width}' data-height='{height}'></label>";

    // Saves the photo of a form, if one was chosen: for a product, or for the store when product is null.
    public static async Task<int> SaveAsync(HttpContext context, Database db, IFormFile? file, int? product)
    {
        if (file is null || file.Length == 0) return 0;
        if (file.Length > Largest) return -14;
        using var memory = new MemoryStream();
        await file.CopyToAsync(memory, context.RequestAborted);
        if (WithoutDetails(memory.ToArray()) is not { } photo) return -14;
        return await db.ExecuteAsync("dbo.Set_Photo", context.RequestAborted, Int("@partner_id", UserId(context)), Id("@product_id", product),
            new SqlParameter("@content", SqlDbType.VarBinary, -1) { Value = photo });
    }

    // A phone writes the place, the time and its own model into a photo. This keeps the picture and drops those parts.
    // Returns null when the file is not a JPEG.
    internal static byte[]? WithoutDetails(byte[] jpeg)
    {
        if (jpeg.Length < 4 || jpeg[0] != 0xFF || jpeg[1] != 0xD8) return null;
        using var clean = new MemoryStream(jpeg.Length);
        clean.Write(jpeg, 0, 2);
        for (int at = 2; at + 4 <= jpeg.Length;)
        {
            if (jpeg[at] != 0xFF) return null;
            int marker = jpeg[at + 1], size = 2 + (jpeg[at + 2] << 8 | jpeg[at + 3]);
            if (marker == 0xDA) { clean.Write(jpeg, at, jpeg.Length - at); return clean.ToArray(); }
            if (at + size > jpeg.Length) return null;
            // APP1 and APP3 to APP13 hold camera details, FE is a comment. APP0, APP2 and APP14 are needed to show the colors.
            if (marker is not (0xE1 or (>= 0xE3 and <= 0xED) or 0xEF or 0xFE)) clean.Write(jpeg, at, size);
            at += size;
        }
        return null;
    }
}
