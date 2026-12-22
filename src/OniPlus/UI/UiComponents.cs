using PeterHan.PLib.UI;
using UnityEngine;
using UnityEngine.UI;

namespace OniPlus.UI
{
	/// <summary>
	/// Displays a cached Texture2D with a fixed aspect-correct layout size. Uses RawImage so
	/// no per-image Sprite wrapper needs separate lifetime management.
	/// </summary>
	internal sealed class TexturePreviewComponent : IUIComponent
	{
		private readonly Texture2D texture;
		private readonly float width;
		private readonly float height;
		private readonly string toolTip;

		public string Name => "TexturePreview";
		public event PUIDelegates.OnRealize OnRealize;

		internal TexturePreviewComponent(Texture2D texture, float width, float height, string toolTip)
		{
			this.texture = texture;
			this.width = width;
			this.height = height;
			this.toolTip = toolTip ?? string.Empty;
		}

		public GameObject Build()
		{
			GameObject go = PUIElements.CreateUI(null, Name);
			LayoutElement layout = go.AddComponent<LayoutElement>();
			layout.preferredWidth = width;
			layout.preferredHeight = height;
			layout.minWidth = width;
			layout.minHeight = height;
			layout.flexibleWidth = 0f;
			layout.flexibleHeight = 0f;
			RawImage image = go.AddComponent<RawImage>();
			image.texture = texture;
			image.color = Color.white;
			image.raycastTarget = false;
			if (!string.IsNullOrEmpty(toolTip))
				PUIElements.SetToolTip(go, toolTip);
			OnRealize?.Invoke(go);
			return go;
		}
	}

	internal static class UiComponents
	{
		internal const int LeftColumnWidth = 340;
		internal const int ReaderUnits = 86;
		internal const int ListUnits = 34;
		internal const int BodyChunkChars = 1500;
		internal static readonly Color ScrollBackColor = new Color(0.04f, 0.05f, 0.07f, 0.55f);

		internal static void AddSectionHeader(PPanel panel, string text)
		{
			panel.AddChild(new PLabel("SectionHeader")
			{
				Text = text,
				TextStyle = PUITuning.Fonts.TextLightStyle,
				FlexSize = new Vector2(1f, 0f)
			}.SetKleiBlueColor());
		}

		internal static void AddWrappedLines(PPanel panel, string name, string text, int maxUnits, int maxLines)
		{
			foreach (string line in UiText.WrapText(text, maxUnits, maxLines))
				panel.AddChild(new PLabel(name) { Text = line, FlexSize = new Vector2(1f, 0f) });
		}

		internal static void AddBodyChunks(PPanel panel, string name, string text, int maxUnits, int maxChars)
		{
			foreach (string chunk in UiText.ChunkText(text, maxUnits, maxChars))
				panel.AddChild(new PLabel(name) { Text = chunk, FlexSize = new Vector2(1f, 0f) });
		}

		internal static PButton MakeButton(string name, string text, string toolTip, PUIDelegates.OnButtonPressed onClick, bool pink, float flexX = 0f, int marginX = 8)
		{
			var button = new PButton(name)
			{
				Text = text,
				ToolTip = toolTip ?? string.Empty,
				OnClick = onClick,
				FlexSize = new Vector2(flexX, 0f),
				Margin = new RectOffset(marginX, marginX, 2, 2)
			};
			if (pink)
				button.SetKleiPinkStyle();
			else
				button.SetKleiBlueStyle();
			return button;
		}

		internal static void FitPreview(Texture2D texture, float maxWidth, float maxHeight, out float width, out float height)
		{
			width = 0f;
			height = 0f;
			if (texture == null || texture.width <= 0 || texture.height <= 0)
				return;
			float aspect = (float)texture.width / texture.height;
			width = maxWidth;
			height = maxWidth / aspect;
			if (height > maxHeight)
			{
				height = maxHeight;
				width = maxHeight * aspect;
			}
			width = Mathf.Max(1f, width);
			height = Mathf.Max(1f, height);
		}
	}
}
