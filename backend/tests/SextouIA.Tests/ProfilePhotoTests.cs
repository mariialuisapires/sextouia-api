using SextouIA.Application.Common;
using SextouIA.Application.Users;

namespace SextouIA.Tests;

public class ProfilePhotoTests
{
    private static readonly DateOnly Hoje = new(2026, 11, 11);
    private readonly TestApp _app = new(Hoje);
    private Guid Maria => _app.UserId;

    // Só o começo de um JPEG (assinatura FF D8 FF): o serviço confere o formato, não desenha a imagem.
    private static string Jpeg(int bytes = 64)
    {
        var data = new byte[bytes];
        data[0] = 0xFF; data[1] = 0xD8; data[2] = 0xFF; data[3] = 0xE0;
        return "data:image/jpeg;base64," + Convert.ToBase64String(data);
    }

    [Fact]
    public async Task UpdatePhoto_Jpeg_GuardaEDevolveNoGet()
    {
        var foto = Jpeg();

        var salva = await _app.UserService.UpdatePhotoAsync(Maria, new UpdatePhotoRequest { Photo = foto });

        Assert.Equal(foto, salva.Photo);
        Assert.Equal(foto, (await _app.UserService.GetPhotoAsync(Maria)).Photo);
    }

    [Fact]
    public async Task UpdatePhoto_PngValido_Aceita()
    {
        var png = "data:image/png;base64," + Convert.ToBase64String([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

        var salva = await _app.UserService.UpdatePhotoAsync(Maria, new UpdatePhotoRequest { Photo = png });

        Assert.Equal(png, salva.Photo);
    }

    [Theory]
    [InlineData("https://exemplo.com/foto.jpg")]                 // não é data URL
    [InlineData("data:image/gif;base64,R0lGODlhAQABAAAAACw=")]   // formato não aceito
    [InlineData("data:image/jpeg;base64,isso não é base64!")]    // base64 inválido
    [InlineData("data:image/jpeg;base64,SGVsbG8gbXVuZG8=")]      // diz JPEG, mas o conteúdo é texto
    public async Task UpdatePhoto_QueNaoEImagemJpegOuPng_LancaBusinessRule(string foto)
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _app.UserService.UpdatePhotoAsync(Maria, new UpdatePhotoRequest { Photo = foto }));
        Assert.Null((await _app.UserService.GetPhotoAsync(Maria)).Photo);
    }

    [Fact]
    public async Task UpdatePhoto_MaiorQueOLimite_LancaBusinessRule()
    {
        var grande = Jpeg(UserService.MaxPhotoBytes + 1);

        var erro = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _app.UserService.UpdatePhotoAsync(Maria, new UpdatePhotoRequest { Photo = grande }));
        Assert.Contains("300 KB", erro.Message);
    }

    [Fact]
    public async Task DeletePhoto_RemoveAFoto()
    {
        await _app.UserService.UpdatePhotoAsync(Maria, new UpdatePhotoRequest { Photo = Jpeg() });

        await _app.UserService.DeletePhotoAsync(Maria);

        Assert.Null((await _app.UserService.GetPhotoAsync(Maria)).Photo);
    }

    [Fact]
    public async Task Photo_UsuarioInexistente_LancaNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _app.UserService.GetPhotoAsync(Guid.NewGuid()));
    }
}
