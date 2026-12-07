using Engine;
using Game;
using Game.Network;

namespace Survivalcraft.Multiplayer;

internal sealed partial class NetworkGameplayHooks {
    public override void GuiUpdate(ComponentGui componentGui) {
        GameWidget gameWidget = componentGui.GameWidget;
        ContainerWidget guiWidget = gameWidget.GuiWidget;
        NetworkStatusWidget networkStatusWidget = FindOrMoveToGuiRoot<NetworkStatusWidget>(guiWidget);
        if (networkStatusWidget == null) {
            networkStatusWidget = new NetworkStatusWidget {
                Name = "NetworkLatencyLabel",
                Color = Color.White,
                DropShadow = true,
                HorizontalAlignment = WidgetAlignment.Far,
                VerticalAlignment = WidgetAlignment.Near,
                MarginLeft = 10f,
                MarginTop = 10f,
                MarginRight = 10f,
                MarginBottom = 10f
            };
            guiWidget.AddChildren(networkStatusWidget);
        }
        networkStatusWidget.Color = Color.White;
        networkStatusWidget.DropShadow = true;
        networkStatusWidget.HorizontalAlignment = WidgetAlignment.Far;
        networkStatusWidget.VerticalAlignment = WidgetAlignment.Near;
        networkStatusWidget.MarginLeft = 10f;
        networkStatusWidget.MarginTop = 10f;
        networkStatusWidget.MarginRight = 10f;
        networkStatusWidget.MarginBottom = 10f;

        if (VersionsManager.CurrentPlatform is VersionsManager.Platform.Android or VersionsManager.Platform.IOS) {
            PlayerNameArrowWidget playerList = FindOrMoveToGuiRoot<PlayerNameArrowWidget>(guiWidget);
            if (playerList == null) {
                playerList = new PlayerNameArrowWidget { Margin = new Vector2(10f) };
                guiWidget.AddChildren(playerList);
            }
            playerList.SetGameWidget(gameWidget);
        }
        else if (guiWidget.Children.Find<MinimapWidget>(false) == null) {
            guiWidget.AddChildren(new MinimapWidget(gameWidget));
        }

        // 聊天位于操作控件层右上角，距右侧边缘 68 像素。
        CanvasWidget controlsWidget = guiWidget.Children.Find<CanvasWidget>("ControlsContainer", false);
        ChatWidget chatWidget = controlsWidget?.Children.Find<ChatWidget>(false)
            ?? guiWidget.Children.Find<ChatWidget>(false);
        if (chatWidget == null) {
            chatWidget = new ChatWidget();
        }
        if (controlsWidget != null && chatWidget.ParentWidget != controlsWidget) {
            chatWidget.ParentWidget?.RemoveChildren(chatWidget);
            controlsWidget.AddChildren(chatWidget);
        }
        else if (controlsWidget == null && chatWidget.ParentWidget != guiWidget) {
            chatWidget.ParentWidget?.RemoveChildren(chatWidget);
            guiWidget.AddChildren(chatWidget);
        }

        chatWidget.HorizontalAlignment = WidgetAlignment.Far;
        chatWidget.VerticalAlignment = WidgetAlignment.Near;
        chatWidget.Margin = new Vector2(68f, 5f);
        chatWidget.SetGameWidget(gameWidget);
    }

    static T FindOrMoveToGuiRoot<T>(ContainerWidget guiWidget) where T : Widget {
        T widget = guiWidget.Children.Find<T>(false);
        if (widget != null && widget.ParentWidget != guiWidget) {
            widget.ParentWidget?.RemoveChildren(widget);
            guiWidget.AddChildren(widget);
        }
        return widget;
    }
}
