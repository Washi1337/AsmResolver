using System.IO;
using System.Linq;
using AsmResolver.PE.Certificates;
using AsmResolver.PE.File;
using Xunit;

namespace AsmResolver.PE.Tests.Certificates
{
    public class CertificateCollectionTest
    {
        [Fact]
        public void ReadHeader()
        {
            var image = PEImage.FromBytes(Properties.Resources.HelloWorld_Signed, TestReaderParameters);
            var certificate = Assert.Single(image.Certificates);
            Assert.Equal(CertificateRevision.Revision_v2_0, certificate.Revision);
            Assert.Equal(CertificateType.PkcsSignedData, certificate.Type);
            Assert.Equal(0x580u, certificate.CreateContentReader().Length);
        }

        [Fact]
        public void RebuildExistingSignature()
        {
            var file = PEFile.FromBytes(Properties.Resources.HelloWorld_Signed);

            var image = PEImage.FromFile(file, TestReaderParameters);
            var certificate = Assert.Single(image.Certificates);
            file.EofData = image.Certificates;

            using var stream = new MemoryStream();
            file.Write(stream);

            var newImage = PEImage.FromStream(stream, TestReaderParameters);
            var newCertificate = Assert.Single(newImage.Certificates);
            Assert.Equal(certificate.Revision, newCertificate.Revision);
            Assert.Equal(certificate.Type, newCertificate.Type);
            Assert.Equal(certificate.CreateContentReader().ReadToEnd(), newCertificate.CreateContentReader().ReadToEnd());
            Assert.Equal(certificate.WriteIntoArray(), newCertificate.WriteIntoArray());
        }

        [Fact]
        public void ReadMultipleCertificates()
        {
            byte[][] contents = [[1, 2, 3, 4], [5, 6, 7, 8, 9, 10, 11, 12], [13, 14, 15]];

            var certificates = new CertificateCollection();
            foreach (byte[] data in contents)
                certificates.Add(new CustomAttributeCertificate(CertificateType.PkcsSignedData, new DataSegment(data)));

            var file = PEFile.FromBytes(Properties.Resources.HelloWorld);
            file.EofData = certificates;
            file.UpdateHeaders();
            file.OptionalHeader.SetDataDirectory(
                DataDirectoryIndex.CertificateDirectory,
                new DataDirectory((uint) certificates.Offset, certificates.GetPhysicalSize()));

            using var stream = new MemoryStream();
            file.Write(stream);

            var newImage = PEImage.FromStream(stream, TestReaderParameters);
            Assert.Equal(contents, newImage.Certificates.Select(c => c.CreateContentReader().ReadToEnd()));
        }
    }
}
