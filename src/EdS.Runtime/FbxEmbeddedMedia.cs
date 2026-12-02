using System;
using System.Collections.Generic;
using System.Text;

namespace EdS.Runtime
{
    /// <summary>V2.94 : une image intégrée à un FBX binaire, rattachée à un matériau (<see cref="FbxEmbeddedMedia.Read"/>).</summary>
    public sealed class FbxEmbeddedImage
    {
        public FbxEmbeddedImage(string material, string slot, string file, byte[] content, string? extension)
        {
            Material = material;
            Slot = slot;
            File = file;
            Content = content;
            Extension = extension;
        }

        /// <summary>Nom du matériau dans le FBX (celui que donne l'import d'Unity : « material », « Scarecrow »).</summary>
        public string Material { get; }

        /// <summary>Propriété du matériau qui lit l'image (« DiffuseColor », « NormalMap »…).</summary>
        public string Slot { get; }

        /// <summary>Nom de fichier relatif noté dans le FBX (« Vache.fbm/Image_0 »).</summary>
        public string File { get; }

        /// <summary>Octets de l'image.</summary>
        public byte[] Content { get; }

        /// <summary>Extension reconnue d'après les octets (« .png », « .jpg »), null si le format n'est pas reconnu.</summary>
        public string? Extension { get; }

        /// <summary>L'image colore le matériau (couleur de base).</summary>
        public bool IsBase => Slot == "DiffuseColor" || Slot == "Maya|baseColor" || Slot == "Maya|TEX_color_map";

        /// <summary>L'image est une carte de relief (normales).</summary>
        public bool IsNormal => Slot == "NormalMap" || Slot == "Bump" || Slot == "Maya|normalCamera" || Slot == "Maya|TEX_normal_map";

        /// <summary>
        /// Le nom de fichier noté dans le FBX n'a pas d'extension d'image : Unity ne sait pas importer l'image intégrée (le matériau sort
        /// sans texture, blanc ou gris).
        /// </summary>
        public bool UnreadableByUnity
        {
            get
            {
                string name = File.Replace('\\', '/');
                int slash = name.LastIndexOf('/');
                if (slash >= 0) name = name.Substring(slash + 1);
                int dot = name.LastIndexOf('.');
                if (dot < 0) return true;
                string ext = name.Substring(dot).ToLowerInvariant();
                return ext != ".png" && ext != ".jpg" && ext != ".jpeg" && ext != ".tga" && ext != ".bmp" && ext != ".psd" && ext != ".tif"
                    && ext != ".tiff" && ext != ".exr" && ext != ".hdr" && ext != ".gif";
            }
        }
    }

    /// <summary>
    /// V2.94 (essai joué du 2 décembre 2026, défaut 18 : vaches, cerfs, loups, épouvantail, lame de l'épée tout blancs) : lecture des images
    /// intégrées d'un FBX binaire. Les modèles Sketchfab convertis (GLB vers FBX) gardent leurs images dans le fichier, mais nommées
    /// « Image_0 » sans extension : l'import d'Unity ne les reconnaît pas et laisse les matériaux sans texture. L'outil de l'éditeur
    /// (<c>EdsEmbeddedTextures</c>) les écrit en fichiers et les rattache. Lecture seule, sans dépendance : les tableaux compressés (sommets)
    /// sont sautés, jamais décompressés ; un fichier mal formé donne une liste vide.
    /// </summary>
    public static class FbxEmbeddedMedia
    {
        private static readonly byte[] Magic = Encoding.ASCII.GetBytes("Kaydara FBX Binary  \0");

        /// <summary>Les octets commencent comme un FBX binaire (en-tête de 23 octets et version).</summary>
        public static bool IsBinaryFbx(byte[] data)
        {
            if (data is null || data.Length < 27) return false;
            for (int i = 0; i < Magic.Length; i++)
                if (data[i] != Magic[i]) return false;
            return true;
        }

        /// <summary>Extension d'image d'après les premiers octets (PNG, JPEG), null sinon.</summary>
        public static string? ExtensionOf(byte[] content)
        {
            if (content is null) return null;
            if (content.Length >= 8 && content[0] == 0x89 && content[1] == 0x50 && content[2] == 0x4E && content[3] == 0x47
                && content[4] == 0x0D && content[5] == 0x0A && content[6] == 0x1A && content[7] == 0x0A) return ".png";
            if (content.Length >= 3 && content[0] == 0xFF && content[1] == 0xD8 && content[2] == 0xFF) return ".jpg";
            return null;
        }

        /// <summary>
        /// Images intégrées rattachées à un matériau (texture reliée à une propriété du matériau, vidéo reliée à la texture et portant ses
        /// octets), dans l'ordre des liaisons du fichier ; liste vide si le fichier n'est pas un FBX binaire lisible.
        /// </summary>
        public static IReadOnlyList<FbxEmbeddedImage> Read(byte[] data)
        {
            var found = new List<FbxEmbeddedImage>();
            if (!IsBinaryFbx(data)) return found;
            List<Node> top;
            try
            {
                int version = BitConverter.ToInt32(data, 23);
                var reader = new Reader(data, version >= 7500);
                top = reader.ReadAll(27);
            }
            catch (FormatException) { return found; }
            catch (ArgumentException) { return found; }
            catch (IndexOutOfRangeException) { return found; }
            catch (OverflowException) { return found; }
            Node? objects = Find(top, "Objects"), connections = Find(top, "Connections");
            if (objects is null || connections is null) return found;
            var kinds = new Dictionary<long, (string Kind, string Name, Node Node)>();
            foreach (Node o in objects.Children)
                if ((o.Name == "Material" || o.Name == "Texture" || o.Name == "Video") && o.Props.Count >= 2 && o.Props[0] is long id && o.Props[1] is string name)
                    kinds[id] = (o.Name, CleanName(name), o);
            var videoOf = new Dictionary<long, Node>();
            foreach (Node c in connections.Children)
                if (c.Name == "C" && c.Props.Count >= 3 && c.Props[0] is string type && type == "OO" && c.Props[1] is long child && c.Props[2] is long parent
                    && kinds.TryGetValue(child, out var v) && v.Kind == "Video" && kinds.TryGetValue(parent, out var t) && t.Kind == "Texture"
                    && !videoOf.ContainsKey(parent))
                    videoOf[parent] = v.Node;
            foreach (Node c in connections.Children)
            {
                if (c.Name != "C" || c.Props.Count < 4 || !(c.Props[0] is string type) || type != "OP" || !(c.Props[1] is long texture)
                    || !(c.Props[2] is long material) || !(c.Props[3] is string slot)) continue;
                if (!kinds.TryGetValue(texture, out var t) || t.Kind != "Texture" || !kinds.TryGetValue(material, out var m) || m.Kind != "Material") continue;
                if (!videoOf.TryGetValue(texture, out Node? video)) continue;
                Node? holder = Find(video.Children, "Content");
                byte[]? content = holder != null && holder.Props.Count > 0 ? holder.Props[0] as byte[] : null;
                if (content is null || content.Length == 0) continue;
                string file = Text(video, "RelativeFilename") ?? Text(t.Node, "RelativeFilename") ?? Text(video, "Filename") ?? Text(t.Node, "FileName") ?? "";
                found.Add(new FbxEmbeddedImage(m.Name, slot, file, content, ExtensionOf(content)));
            }
            return found;
        }

        /// <summary>Nom d'objet FBX sans sa classe (« material\0\u0001Material » donne « material »).</summary>
        public static string CleanName(string name)
        {
            int zero = name.IndexOf('\0');
            return zero >= 0 ? name.Substring(0, zero) : name;
        }

        private static string? Text(Node node, string child)
        {
            Node? n = Find(node.Children, child);
            return n != null && n.Props.Count > 0 ? n.Props[0] as string : null;
        }

        private static Node? Find(List<Node> nodes, string name)
        {
            foreach (Node n in nodes)
                if (n.Name == name) return n;
            return null;
        }

        private sealed class Node
        {
            public Node(string name) => Name = name;
            public string Name { get; }
            public List<object?> Props { get; } = new List<object?>();
            public List<Node> Children { get; } = new List<Node>();
        }

        /// <summary>Lecteur des enregistrements de nœuds (format 7.x ; décalages sur 64 bits à partir de 7.5).</summary>
        private sealed class Reader
        {
            private readonly byte[] _data;
            private readonly bool _wide;
            private const int MaxDepth = 64;

            public Reader(byte[] data, bool wide)
            {
                _data = data;
                _wide = wide;
            }

            public List<Node> ReadAll(int at)
            {
                var nodes = new List<Node>();
                int position = at;
                while (position < _data.Length)
                {
                    Node? node = ReadNode(ref position, 0);
                    if (node is null) break;
                    nodes.Add(node);
                }
                return nodes;
            }

            private Node? ReadNode(ref int position, int depth)
            {
                if (depth > MaxDepth) throw new FormatException("FBX trop profond.");
                long end, count;
                if (_wide)
                {
                    Need(position, 25);
                    end = BitConverter.ToInt64(_data, position);
                    count = BitConverter.ToInt64(_data, position + 8);
                    position += 24;
                }
                else
                {
                    Need(position, 13);
                    end = BitConverter.ToUInt32(_data, position);
                    count = BitConverter.ToUInt32(_data, position + 4);
                    position += 12;
                }
                int nameLength = _data[position++];
                if (end == 0) return null;
                if (end > _data.Length || end < position || count < 0 || count > int.MaxValue) throw new FormatException("Nœud FBX hors du fichier.");
                Need(position, nameLength);
                var node = new Node(Encoding.ASCII.GetString(_data, position, nameLength));
                position += nameLength;
                for (long i = 0; i < count; i++) node.Props.Add(ReadProperty(ref position));
                while (position < end)
                {
                    Node? child = ReadNode(ref position, depth + 1);
                    if (child is null) break;
                    node.Children.Add(child);
                }
                position = checked((int)end);
                return node;
            }

            private object? ReadProperty(ref int position)
            {
                Need(position, 1);
                char type = (char)_data[position++];
                switch (type)
                {
                    case 'Y': Need(position, 2); position += 2; return (long)BitConverter.ToInt16(_data, position - 2);
                    case 'C': Need(position, 1); position += 1; return _data[position - 1] != 0;
                    case 'I': Need(position, 4); position += 4; return (long)BitConverter.ToInt32(_data, position - 4);
                    case 'F': Need(position, 4); position += 4; return (double)BitConverter.ToSingle(_data, position - 4);
                    case 'D': Need(position, 8); position += 8; return BitConverter.ToDouble(_data, position - 8);
                    case 'L': Need(position, 8); position += 8; return BitConverter.ToInt64(_data, position - 8);
                    case 'f': case 'd': case 'l': case 'i': case 'b':
                    {
                        Need(position, 12);
                        uint compressed = BitConverter.ToUInt32(_data, position + 8);
                        position += 12;
                        Need(position, checked((int)compressed));
                        position += (int)compressed;   // tableau sauté (jamais décompressé)
                        return null;
                    }
                    case 'S':
                    {
                        Need(position, 4);
                        int length = checked((int)BitConverter.ToUInt32(_data, position));
                        position += 4;
                        Need(position, length);
                        string s = Encoding.UTF8.GetString(_data, position, length);
                        position += length;
                        return s;
                    }
                    case 'R':
                    {
                        Need(position, 4);
                        int length = checked((int)BitConverter.ToUInt32(_data, position));
                        position += 4;
                        Need(position, length);
                        var bytes = new byte[length];
                        Buffer.BlockCopy(_data, position, bytes, 0, length);
                        position += length;
                        return bytes;
                    }
                    default: throw new FormatException("Type de propriété FBX inconnu : " + type);
                }
            }

            private void Need(int position, int length)
            {
                if (length < 0 || position < 0 || position > _data.Length - length) throw new FormatException("FBX tronqué.");
            }
        }
    }
}
