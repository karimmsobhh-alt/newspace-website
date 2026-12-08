using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewSpace.Api;

var seedPath = args.Length > 0 ? args[0] : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../content/seed.json"));
if (!File.Exists(seedPath)) throw new Exception("Supply the canonical seed path as the first argument.");
var seed = JsonNode.Parse(File.ReadAllText(seedPath))!;
var validator = new ContentValidator();
validator.SetTemplate(Element(seed));
var passed = 0;
Test("canonical bilingual seed", () => validator.Validate(Element(seed)));
Reject("missing locale", n => n["locales"]!.AsObject().Remove("ar"));
Reject("missing required nested key", n => n["locales"]!["en"]!["home"]!.AsObject().Remove("title"));
Reject("schemaVersion wrong type", n => n["schemaVersion"] = "1");
Reject("schemaVersion unsupported", n => n["schemaVersion"] = 2);
Reject("empty translated text", n => n["locales"]!["ar"]!["home"]!["title"] = " ");
Reject("HTML text", n => n["locales"]!["en"]!["home"]!["title"] = "<script>alert(1)</script>");
Reject("javascript URL", n => n["settings"]!["logoUrl"] = "javascript:alert(1)");
Reject("data URL", n => n["settings"]!["heroImageUrl"] = "data:image/png;base64,a");
Reject("protocol-relative URL", n => n["settings"]!["profileUrl"] = "//evil.test/file.pdf");
Reject("path traversal", n => n["settings"]!["logoUrl"] = "/assets/%2e%2e/admin");
Reject("bilingual ID mismatch", n => n["locales"]!["ar"]!["services"]![0]!["id"] = "other-service");
Reject("duplicate array IDs", n => { n["locales"]!["en"]!["services"]![1]!["id"] = "custom-software"; n["locales"]!["ar"]!["services"]![1]!["id"] = "custom-software"; });
Reject("nonempty canonical array cannot be emptied", n => { n["locales"]!["en"]!["services"] = new JsonArray(); n["locales"]!["ar"]!["services"] = new JsonArray(); });
Reject("unknown root fields", n => n["rawHtml"] = "no");
Test("safe asset, media and HTTPS references", () => {
    Assert(Input.SafeUrl("/assets/logo.png")); Assert(Input.SafeUrl("/api/media/00000000-0000-0000-0000-000000000001")); Assert(Input.SafeUrl("https://cdn.example.com/image.png"));
    Assert(!Input.SafeUrl("http://cdn.example.com/image.png")); Assert(!Input.SafeUrl("https://user:secret@example.com/image.png"));
});
var validInquiry = new InquiryRequest("Test User", "user@example.com", "", "not-sure", "", "", "en", "");
Test("optional inquiry fields accepted", () => Input.ValidateInquiry(validInquiry));
Test("all six service IDs accepted", () => { foreach (var service in Input.Services) Input.ValidateInquiry(validInquiry with { Service = service }); });
Test("invalid inquiry email rejected", () => ExpectInput(() => Input.ValidateInquiry(validInquiry with { Email = "invalid" })));
Test("unknown inquiry service rejected", () => ExpectInput(() => Input.ValidateInquiry(validInquiry with { Service = "unknown" })));
Test("oversized inquiry rejected", () => ExpectInput(() => Input.ValidateInquiry(validInquiry with { Message = new string('x', 6001) })));
Test("control characters rejected", () => ExpectInput(() => Input.ValidateInquiry(validInquiry with { Name = "Test\0User" })));
Test("password bounds", () => { Input.ValidatePassword("a strong new password"); ExpectInput(() => Input.ValidatePassword("short")); ExpectInput(() => Input.ValidatePassword(new string('x',257))); });
Test("salted constant-time PBKDF2 verification", () => {
    var passwords = new PasswordService(); var first = passwords.Hash("a strong new password"); var second = passwords.Hash("a strong new password");
    Assert(first != second); Assert(passwords.Verify(first,"a strong new password")); Assert(!passwords.Verify(first,"wrong password")); Assert(!passwords.Verify(null,"a strong new password")); Assert(!passwords.Verify("malformed","a strong new password"));
});
Test("256-bit opaque tokens", () => { var token = SessionAuthenticationHandler.NewToken(); Assert(token.Length == 43); Assert(token != SessionAuthenticationHandler.NewToken()); });
Test("PDF signature and matching extension", () => {
    var pdf = Encoding.ASCII.GetBytes("%PDF-1.7\nminimal test\n%%EOF\n"); Assert(MediaValidation.Detect(pdf,".pdf") == "application/pdf"); Assert(MediaValidation.Detect(pdf,".html") is null); Assert(MediaValidation.Detect(Encoding.ASCII.GetBytes("<html>no</html>"),".pdf") is null);
});
Test("JPEG signature and matching extension", () => {
    var jpg = new byte[] { 0xff,0xd8,0xff,0xe0,0xff,0xd9 }; Assert(MediaValidation.Detect(jpg,".jpg") == "image/jpeg"); Assert(MediaValidation.Detect(jpg,".png") is null);
});
Test("PNG signatures", () => {
    var png = new byte[33]; new byte[] {137,80,78,71,13,10,26,10}.CopyTo(png,0); Encoding.ASCII.GetBytes("IHDR").CopyTo(png,12); Encoding.ASCII.GetBytes("IEND").CopyTo(png,25);
    Assert(MediaValidation.Detect(png,".png") == "image/png"); png[0]=0; Assert(MediaValidation.Detect(png,".png") is null);
});
Test("WebP signature and RIFF size", () => {
    var webp = new byte[20]; Encoding.ASCII.GetBytes("RIFF").CopyTo(webp,0); BinaryPrimitives.WriteUInt32LittleEndian(webp.AsSpan(4),12); Encoding.ASCII.GetBytes("WEBPVP8 ").CopyTo(webp,8);
    Assert(MediaValidation.Detect(webp,".webp") == "image/webp"); webp[4]=0; Assert(MediaValidation.Detect(webp,".webp") is null);
});
Test("SVG and HTML rejected", () => { Assert(MediaValidation.Detect(Encoding.ASCII.GetBytes("<svg></svg>"),".svg") is null); Assert(MediaValidation.Detect(Encoding.ASCII.GetBytes("<html></html>"),".html") is null); });
Console.WriteLine($"PASS: {passed} offline contract checks. No HTTP server or database was started.");

void Test(string name, Action action) { action(); passed++; Console.WriteLine("PASS " + name); }
void Reject(string name, Action<JsonNode> mutate) { Test(name, () => { var copy = seed.DeepClone(); mutate(copy); ExpectInput(() => validator.Validate(Element(copy))); }); }
static JsonElement Element(JsonNode node) => JsonSerializer.SerializeToElement(node);
static void Assert(bool condition) { if (!condition) throw new Exception("Assertion failed."); }
static void ExpectInput(Action action) { try { action(); } catch (InputException) { return; } throw new Exception("Expected input rejection."); }
