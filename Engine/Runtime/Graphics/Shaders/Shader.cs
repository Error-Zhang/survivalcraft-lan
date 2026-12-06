using Silk.NET.OpenGLES;
using System.Text;
using System.Xml.Linq;

namespace Engine.Graphics {
    public class Shader : GraphicsResource {
        public Dictionary<string, ShaderParameter> m_parametersByName;
        public ShaderParameter[] m_parameters;
        public string m_vertexShaderCode;
        public string m_pixelShaderCode;
        public ShaderMacro[] m_shaderMacros;
        public struct ShaderAttributeData {
            public string Semantic;

            public int Location;
        }

        public struct VertexAttributeData {
            public int Size;

            public VertexAttribPointerType Type;

            public bool Normalize;

            public int Offset;
        }

        public int m_program;
        public Dictionary<VertexDeclaration, VertexAttributeData[]> m_vertexAttributeDataByDeclaration = [];
        public List<ShaderAttributeData> m_shaderAttributeData = [];
        public ShaderParameter m_glymulParameter;

        public string DebugName {
            get {
                return string.Empty;
            }
            // ReSharper disable ValueParameterNotUsed
            set
            // ReSharper restore ValueParameterNotUsed
            {
                // For Direct3D backend
            }
        }

        public virtual ShaderParameter GetParameter(string name, bool allowNull = false) =>
            m_parametersByName.TryGetValue(name, out ShaderParameter value) ? value :
            allowNull ? new ShaderParameter("null", ShaderParameterType.Null) :
            throw new InvalidOperationException($"Parameter \"{name}\" not found.");

        public override int GetGpuMemoryUsage() => 16384;

        public virtual void PrepareForDrawingOverride() { }

        public virtual void InitializeShader(string vertexShaderCode, string pixelShaderCode, ShaderMacro[] shaderMacros) {
            ArgumentNullException.ThrowIfNull(vertexShaderCode);
            ArgumentNullException.ThrowIfNull(pixelShaderCode);
            ArgumentNullException.ThrowIfNull(shaderMacros);
            m_vertexShaderCode = vertexShaderCode;
            m_pixelShaderCode = pixelShaderCode;
            m_shaderMacros = (ShaderMacro[])shaderMacros.Clone();
        }

        public object Tag { get; set; }

        public ReadOnlyList<ShaderParameter> Parameters => new(m_parameters);

        public virtual void Construct(string vertexShaderCode, string pixelShaderCode, params ShaderMacro[] shaderMacros) {
            try {
                InitializeShader(vertexShaderCode, pixelShaderCode, shaderMacros);
                CompileShaders();
            }
            catch {
                Dispose();
                throw;
            }
        }

        public Shader() { }

        public Shader(string vertexShaderCode, string pixelShaderCode, params ShaderMacro[] shaderMacros) {
            Construct(vertexShaderCode, pixelShaderCode, shaderMacros);
        }

        public override void Dispose() {
            base.Dispose();
            DeleteShaders();
        }

        public virtual void PrepareForDrawing() {
            m_glymulParameter.SetValue(Display.RenderTarget != null ? -1f : 1f);
            PrepareForDrawingOverride();
        }

        public virtual VertexAttributeData[] GetVertexAttribData(VertexDeclaration vertexDeclaration) {
            if (!m_vertexAttributeDataByDeclaration.TryGetValue(vertexDeclaration, out VertexAttributeData[] value)) {
                value = new VertexAttributeData[8];
                foreach (ShaderAttributeData shaderAttributeDatum in m_shaderAttributeData) {
                    VertexElement vertexElement = null;
                    for (int i = 0; i < vertexDeclaration.m_elements.Length; i++) {
                        if (vertexDeclaration.m_elements[i].Semantic == shaderAttributeDatum.Semantic) {
                            vertexElement = vertexDeclaration.m_elements[i];
                            break;
                        }
                    }
                    if (!(vertexElement != null)) {
                        throw new InvalidOperationException($"VertexElement not found for shader attribute \"{shaderAttributeDatum.Semantic}\".");
                    }
                    value[shaderAttributeDatum.Location] = new VertexAttributeData {
                        Size = vertexElement.Format.GetElementsCount(), Offset = vertexElement.Offset
                    };
                    GLWrapper.TranslateVertexElementFormat(
                        vertexElement.Format,
                        out value[shaderAttributeDatum.Location].Type,
                        out value[shaderAttributeDatum.Location].Normalize
                    );
                }
                m_vertexAttributeDataByDeclaration.Add(vertexDeclaration, value);
            }
            return value;
        }

        public static void ParseShaderMetadata(string shaderCode,
            Dictionary<string, string> semanticsByAttribute,
            Dictionary<string, string> samplersByTexture) {
            string[] array = shaderCode.Split('\n');
            for (int i = 0; i < array.Length; i++) {
                try {
                    string text = array[i];
                    text = text.Trim();
                    if (text.StartsWith("//")) {
                        text = text.Substring(2).TrimStart();
                        if (text.StartsWith('<')
                            && text.EndsWith("/>")) {
                            XElement xElement = XElement.Parse(text);
                            if (xElement.Name == "Semantic") {
                                XAttribute attribute = xElement.Attribute("Attribute");
                                if (attribute == null) {
                                    throw new InvalidOperationException("Missing \"Attribute\" attribute in shader metadata.");
                                }
                                XAttribute name = xElement.Attribute("Name");
                                if (name == null) {
                                    throw new InvalidOperationException("Missing \"Name\" attribute in shader metadata.");
                                }
                                semanticsByAttribute.Add(attribute.Value, name.Value);
                            }
                            else {
                                if (!(xElement.Name == "Sampler")) {
                                    throw new InvalidOperationException("Unrecognized shader metadata node.");
                                }
                                XAttribute texture = xElement.Attribute("Texture");
                                if (texture == null) {
                                    throw new InvalidOperationException("Missing \"Texture\" attribute in shader metadata.");
                                }
                                XAttribute name = xElement.Attribute("Name");
                                if (name == null) {
                                    throw new InvalidOperationException("Missing \"Name\" attribute in shader metadata.");
                                }
                                samplersByTexture.Add(texture.Value, name.Value);
                            }
                        }
                    }
                }
                catch (Exception ex) {
                    throw new InvalidOperationException($"Error in shader metadata, line {i + 1}. {ex.Message}");
                }
            }
        }

        /// <summary>
        /// 提取着色器中的版本指令信息，跳过元数据注释
        /// </summary>
        static (int version, bool isEs, int versionLineIndex) ExtractVersionInfo(string shaderCode) {
            string[] lines = shaderCode.Split('\n');
            for (int i = 0; i < lines.Length; i++) {
                string line = lines[i].Trim();
                // 跳过元数据注释
                if (line.StartsWith("// <")
                    || line.StartsWith("//<")) {
                    continue;
                }
                // 跳过普通注释和空行
                if (line.StartsWith("//")
                    || string.IsNullOrWhiteSpace(line)) {
                    continue;
                }
                // 找到 #version 指令
                if (line.StartsWith("#version ")) {
                    string[] parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 2) {
                        int version = int.Parse(parts[1]);
                        bool isEs = parts.Length >= 3 && parts[2] == "es";
                        return (version, isEs, i);
                    }
                }
                // 遇到非版本指令，停止搜索
                break;
            }
            return (100, false, -1);
        }

        public virtual string PrependShaderMacros(string shaderCode, ShaderMacro[] shaderMacros, bool isVertexShader) {
            var (version, isEs, versionLineIndex) = ExtractVersionInfo(shaderCode);

            StringBuilder str = new();

            // 添加版本指令（必须在最前面）
            if (version >= 300 || isEs) {
                str.AppendLine($"#version {version} es");
            }
            else {
                str.AppendLine($"#version {version}");
            }

            str.AppendLine("#define GLSL");

            if (isVertexShader) {
                if (!Display.UseReducedZRange) {
                    str.AppendLine("#define OPENGL_POSITION_FIX gl_Position.y *= u_glymul; gl_Position.z = 2.0 * gl_Position.z - gl_Position.w;");
                }
                else {
                    str.AppendLine("#define OPENGL_POSITION_FIX gl_Position.y *= u_glymul;");
                }
                str.AppendLine("uniform float u_glymul;");
            }

            foreach (ShaderMacro shaderMacro in shaderMacros) {
                str.AppendLine($"#define {shaderMacro.Name} {shaderMacro.Value}");
            }

            str.AppendLine("#line 1");

            // 移除原始的版本指令行
            if (versionLineIndex >= 0) {
                string[] lines = shaderCode.Split('\n');
                lines[versionLineIndex] = "// " + lines[versionLineIndex];
                shaderCode = string.Join("\n", lines);
            }

            return str.ToString() + shaderCode;
        }

        public override void HandleDeviceLost() {
            DeleteShaders();
        }

        public override void HandleDeviceReset() {
            CompileShaders();
        }

        public virtual void CompileShaders() {
            VerifyNotDisposed();
            Dictionary<string, string> semanticsByAttribute = [];
            Dictionary<string, string> samplersByTexture = [];
            ParseShaderMetadata(m_vertexShaderCode, semanticsByAttribute, samplersByTexture);
            ParseShaderMetadata(m_pixelShaderCode, semanticsByAttribute, samplersByTexture);

            uint vertexShader = 0;
            uint pixelShader = 0;
            uint program = 0;
            try {
                vertexShader = CompileStage(ShaderType.VertexShader, PrependShaderMacros(m_vertexShaderCode, m_shaderMacros, true));
                pixelShader = CompileStage(ShaderType.FragmentShader, PrependShaderMacros(m_pixelShaderCode, m_shaderMacros, false));
                program = GLWrapper.GL.CreateProgram();
                GLWrapper.GL.AttachShader(program, vertexShader);
                GLWrapper.GL.AttachShader(program, pixelShader);
                GLWrapper.GL.LinkProgram(program);
                GLWrapper.GL.GetProgram(program, ProgramPropertyARB.LinkStatus, out int linkStatus);
                if (linkStatus != 1) {
                    throw new InvalidOperationException($"Error linking program.\n{GLWrapper.GL.GetProgramInfoLog(program)}");
                }
                GLWrapper.GL.DetachShader(program, vertexShader);
                GLWrapper.GL.DetachShader(program, pixelShader);

                List<ShaderAttributeData> attributes = ReadAttributes(program, semanticsByAttribute);
                (Dictionary<string, ShaderParameter> parametersByName, List<UniformBinding> bindings) = ReadUniformBindings(program, samplersByTexture);
                ShaderParameter[] activeParameters = new ShaderParameter[bindings.Count];
                for (int i = 0; i < bindings.Count; i++) {
                    activeParameters[i] = bindings[i].Parameter;
                }

                ShaderParameter glymul = parametersByName.GetValueOrDefault("u_glymul") ?? new ShaderParameter("null", ShaderParameterType.Null);

                // 新程序通过链接和反射后再替换旧程序，失败时仍可继续使用原来的绑定。
                DeleteShaders();
                m_program = (int)program;
                program = 0;
                m_shaderAttributeData = attributes;
                m_vertexAttributeDataByDeclaration.Clear();
                m_parametersByName = parametersByName;
                m_parameters = activeParameters;
                foreach (UniformBinding binding in bindings) {
                    binding.Parameter.Location = binding.Location;
                    binding.Parameter.IsChanged = true;
                }
                m_glymulParameter = glymul;
            }
            finally {
                if (program != 0) {
                    GLWrapper.DeleteProgram((int)program);
                }
                if (pixelShader != 0) {
                    GLWrapper.GL.DeleteShader(pixelShader);
                }
                if (vertexShader != 0) {
                    GLWrapper.GL.DeleteShader(vertexShader);
                }
            }
        }

        static List<ShaderAttributeData> ReadAttributes(uint program, Dictionary<string, string> semanticsByAttribute) {
            GLWrapper.GL.GetProgram(program, ProgramPropertyARB.ActiveAttributes, out int count);
            List<ShaderAttributeData> attributes = new(count);
            for (uint i = 0; i < count; i++) {
                GLWrapper.GL.GetActiveAttrib(program, i, 256u, out _, out _, out AttributeType _, out string name);
                int location = GLWrapper.GL.GetAttribLocation(program, name);
                if (!semanticsByAttribute.TryGetValue(name, out string semantic)) {
                    throw new InvalidOperationException($"Attribute \"{name}\" has no semantic defined in shader metadata.");
                }
                attributes.Add(new ShaderAttributeData { Location = location, Semantic = semantic });
            }
            return attributes;
        }

        readonly record struct UniformBinding(ShaderParameter Parameter, int Location);

        (Dictionary<string, ShaderParameter>, List<UniformBinding>) ReadUniformBindings(uint program, Dictionary<string, string> samplersByTexture) {
            GLWrapper.GL.GetProgram(program, ProgramPropertyARB.ActiveUniforms, out int count);
            List<UniformBinding> bindings = new(count);
            Dictionary<string, ShaderParameter> byName = m_parametersByName == null ? [] : new(m_parametersByName);
            HashSet<string> activeNames = [];
            for (uint i = 0; i < count; i++) {
                GLWrapper.GL.GetActiveUniform(program, i, 256u, out _, out int size, out UniformType type, out string name);
                int location = GLWrapper.GL.GetUniformLocation(program, name);
                ShaderParameterType parameterType = GLWrapper.TranslateActiveUniformType(type);
                int bracket = name.IndexOf('[');
                if (bracket >= 0) {
                    name = name[..bracket];
                }
                AddBinding(name, parameterType, size, location);

                if (parameterType is ShaderParameterType.Texture2D or ShaderParameterType.Texture2DArray) {
                    if (!samplersByTexture.TryGetValue(name, out string sampler)) {
                        throw new InvalidOperationException($"Texture \"{name}\" has no sampler defined in shader metadata.");
                    }
                    AddBinding(sampler, ShaderParameterType.Sampler2D, 1, int.MaxValue);
                }
            }
            return (byName, bindings);

            void AddBinding(string name, ShaderParameterType type, int size, int location) {
                if (!activeNames.Add(name)) {
                    throw new InvalidOperationException($"Multiple bindings for shader parameter \"{name}\".");
                }
                // 现有渲染器会保留参数引用，类型与大小相同时继续使用它存储的值。
                if (!byName.TryGetValue(name, out ShaderParameter parameter) || parameter.Type != type || parameter.Count != size) {
                    parameter = new ShaderParameter(this, name, type, size);
                    byName[name] = parameter;
                }
                bindings.Add(new UniformBinding(parameter, location));
            }
        }

        static uint CompileStage(ShaderType type, string source) {
            uint shader = GLWrapper.GL.CreateShader(type);
            try {
                GLWrapper.GL.ShaderSource(shader, source);
                GLWrapper.GL.CompileShader(shader);
                GLWrapper.GL.GetShader(shader, ShaderParameterName.CompileStatus, out int status);
                if (status == 0) {
                    throw new InvalidOperationException($"Shader compilation failed ({type}): {GLWrapper.GL.GetShaderInfoLog(shader)}");
                }
                return shader;
            }
            catch {
                GLWrapper.GL.DeleteShader(shader);
                throw;
            }
        }

        public virtual void DeleteShaders() {
            if (m_program != 0) {
                GLWrapper.DeleteProgram(m_program);
                m_program = 0;
            }
        }
    }
}
