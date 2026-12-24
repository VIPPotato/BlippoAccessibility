using System.Collections.Generic;
using NobleRobot;

namespace BlippoAccess
{
    internal static class LocTranslations
    {
        // Each row supplies the three selectable game languages other than English.
        private static readonly Dictionary<string, (string Es, string PtBr, string ZhHans)> ByKey = new()
        {
            ["mod_loaded"] = ("BlippoAccess cargado. Pulsa F1 para obtener ayuda.", "BlippoAccess carregado. Pressione F1 para ouvir a ajuda.", "BlippoAccess 已加载。按 F1 获取帮助。"),
            ["help_keys"] = ("F1, ayuda. F2, pantalla actual. F5, repetir. F3 y F4, retroceder y avanzar en el historial. F6, tiempo transcurrido en la emisión o leer la sección de créditos. Control con flecha arriba o abajo, leer línea por línea. F12, modo de depuración.", "F1, ajuda. F2, tela atual. F5, repetir. F3 e F4, voltar e avançar no histórico. F6, tempo decorrido na transmissão ou leitura da seção dos créditos. Ctrl com a seta para cima ou para baixo, leitura linha por linha. F12, modo de depuração.", "F1 帮助。F2 当前界面。F5 重复上一条。F3 和 F4 在历史记录中向前或向后浏览。F6 播报节目已播放的时间，或朗读当前演职员表章节。Ctrl 加上、下方向键逐行查看。F12 调试模式。"),
            ["current_screen"] = ("Pantalla actual: {0}", "Tela atual: {0}", "当前界面：{0}"),
            ["current_screen_detail"] = ("{0}. {1}", "{0}. {1}", "{0}。{1}"),
            ["progress_developer_menu"] = ("Menú de depuración: {0}", "Menu de depuração: {0}", "调试菜单：{0}"),
            ["progress_developer_panel"] = ("Información de depuración: {0}", "Informações de depuração: {0}", "调试信息：{0}"),
            ["history_end"] = ("Fin del historial", "Fim do histórico", "已到历史记录末尾"),
            ["line_no_text"] = ("No hay texto para leer", "Não há texto para ler", "没有可读文本"),
            ["line_number"] = ("Línea {0} de {1}", "Linha {0} de {1}", "第 {0} 行，共 {1} 行"),
            ["line_end"] = ("Fin del texto", "Fim do texto", "已到文本末尾"),
            ["line_start"] = ("Inicio del texto", "Início do texto", "已到文本开头"),
            ["screen_control_menu"] = ("Menú de control", "Menu de controle", "控制菜单"),
            ["screen_messages"] = ("Mensajes", "Mensagens", "邮件"),
            ["screen_tuner"] = ("Calibración del sintonizador", "Calibração do sintonizador", "调谐器校准"),
            ["screen_packette"] = ("Cargar Packette", "Carregar Packette", "加载 Packette"),
            ["screen_credits"] = ("Créditos", "Créditos", "演职员表"),
            ["screen_guide"] = ("Guía de programación", "Guia de programação", "节目指南"),
            ["screen_broadcast"] = ("Emisión", "Transmissão", "节目播放"),
            ["screen_femtofax"] = ("Femtofax", "Femtofax", "Femtofax"),
            ["screen_signal_loss"] = ("Señal perdida", "Sinal perdido", "信号已丢失"),
            ["reset_warning"] = ("Si eliges Sí, se borrará la partida guardada.", "Escolher Sim apaga o progresso salvo.", "选择“是”会删除存档。"),
            ["reset_action"] = ("Restablecer de fábrica", "Restaurar padrões de fábrica", "恢复出厂设置"),
            ["menu_current"] = ("{0}, valor actual", "{0}, valor atual", "{0}，当前值"),
            ["reset_confirm"] = ("{0}. Se borrará la partida guardada.", "{0}. Apaga o progresso salvo.", "{0}。此操作会删除存档。"),
            ["menu_note_value"] = ("{0}: {1}", "{0}: {1}", "{0}：{1}"),
            ["volume_value"] = ("{0} de {1}, {2}", "{0} de {1}, {2}", "共 {1} 级，当前第 {0} 级，{2}"),
            ["volume_mute"] = ("silencio", "mudo", "静音"),
            ["volume_reduced"] = ("bajo", "baixo", "较低"),
            ["volume_moderate"] = ("medio", "médio", "中等"),
            ["volume_elevated"] = ("alto", "alto", "较高"),
            ["volume_full"] = ("máximo", "máximo", "最大"),
            ["guide_channel"] = ("Canal {0}", "Canal {0}", "频道 {0}"),
            ["guide_rated"] = ("Clasificación: {0}", "Classificação: {0}", "分级：{0}"),
            ["guide_return"] = ("Volver a la emisión", "Voltar à transmissão", "返回播放界面"),
            ["packette_scan_complete"] = ("Búsqueda completada", "Busca concluída", "扫描完成"),
            ["packette_nav_hint"] = ("Usa las flechas arriba y abajo para navegar por la guía de programación.", "Use as setas para cima e para baixo para navegar pelo guia de programação.", "用上、下方向键浏览节目指南。"),
            ["progress_archive_row"] = ("{0}, {1}", "{0}, {1}", "{0}，{1}"),
            ["signal_warning"] = ("Aviso de señal", "Aviso de sinal", "信号警告"),
            ["signal_prompt"] = ("Pérdida de señal", "Perda de sinal", "信号丢失"),
            ["signal_force"] = ("Señal perdida", "Sinal perdido", "信号已丢失"),
            ["femtofax_welcome"] = ("Pantalla de bienvenida", "Tela de boas-vindas", "欢迎界面"),
            ["femtofax_program_list"] = ("Lista de programas", "Lista de programas", "节目列表"),
            ["femtofax_program_preview"] = ("Vista previa del programa", "Prévia do programa", "节目预览"),
            ["femtofax_message_position"] = ("Mensaje {0} de {1}", "Mensagem {0} de {1}", "第 {0} 条消息，共 {1} 条"),
            ["femtofax_message_open"] = ("Mensaje abierto", "Mensagem aberta", "已打开消息"),
            ["femtofax_rating"] = ("Valoración: {0}", "Avaliação: {0}", "评分：{0}"),
            ["femtofax_one_star"] = ("Valoración: 1 estrella", "Avaliação: 1 estrela", "评分：1 星"),
            ["femtofax_multiple_stars"] = ("Valoración: {0} estrellas", "Avaliação: {0} estrelas", "评分：{0} 星"),
            ["broadcast_elapsed"] = ("{0} de {1} segundos, {2} por ciento", "{0} de {1} segundos, {2} por cento", "已播放 {0} 秒，共 {1} 秒，进度百分之 {2}"),
            ["broadcast_elapsed_unavailable"] = ("El tiempo transcurrido solo está disponible en la pantalla de emisión", "O tempo decorrido só está disponível na tela de transmissão", "只能在播放界面查看已播放时间"),
            ["broadcast_elapsed_failed"] = ("Tiempo transcurrido no disponible", "Tempo decorrido indisponível", "无法获取已播放时间"),
            ["broadcast_channel"] = ("Canal {0}, {1}", "Canal {0}, {1}", "频道 {0}，{1}"),
            ["broadcast_channel_number"] = ("Canal {0}", "Canal {0}", "频道 {0}"),
            ["broadcast_static_only"] = ("Esta emisión muestra nieve a propósito", "Esta transmissão mostra chuvisco de propósito", "此节目特意播放雪花画面"),
            ["new_message_alert"] = ("Nuevo mensaje recibido", "Nova mensagem recebida", "收到新邮件"),
            ["tuner_locked"] = ("fijado", "travado", "已锁定"),
            ["tuner_unlocked"] = ("sin fijar", "destravado", "未锁定"),
            ["tuner_all_tuned"] = ("Todas las frecuencias están fijadas", "Todas as frequências estão travadas", "所有频率均已锁定"),
            ["credits_section"] = ("Créditos", "Créditos", "演职员表"),
            ["credits_unavailable"] = ("Los créditos no están en pantalla", "Os créditos não estão na tela", "当前未显示演职员表"),
            ["credits_not_ready"] = ("Los créditos todavía no se pueden leer", "Os créditos ainda não estão prontos para leitura", "演职员表尚未就绪"),
            ["credits_section_empty"] = ("{0}, sin entradas", "{0}, sem itens", "{0}，没有条目"),
            ["credits_entry"] = ("{0}, {1}", "{0}, {1}", "{0}，{1}"),
            ["credits_logo"] = ("Logotipo de {0}", "Logotipo de {0}", "{0}标志"),
            ["pointer_focus"] = ("Puntero sobre {0}", "Ponteiro sobre {0}", "指针位于{0}"),
            ["pointer_focus_unavailable"] = ("{0}, no disponible", "{0}, indisponível", "{0}，不可用"),
            ["pointer_channel_up"] = ("Canal siguiente", "Próximo canal", "下一频道"),
            ["pointer_channel_down"] = ("Canal anterior", "Canal anterior", "上一频道"),
            ["pointer_captions"] = ("Subtítulos para sordos", "Legendas descritivas", "隐藏式字幕"),
            ["pointer_info_panel"] = ("Panel de información", "Painel de informações", "信息面板"),
            ["pointer_low_data"] = ("Modo de datos reducidos", "Modo de economia de dados", "低流量模式"),
            ["pointer_guide"] = ("Guía de programación", "Guia de programação", "节目指南"),
            ["pointer_control_menu"] = ("Menú de control", "Menu de controle", "控制菜单"),
            ["pointer_messages"] = ("Mensajes", "Mensagens", "邮件"),
            ["pointer_credits"] = ("Créditos", "Créditos", "演职员表"),
            ["pointer_tuner"] = ("Calibración del sintonizador", "Calibração do sintonizador", "调谐器校准"),
            ["pointer_packette"] = ("Cargar Packette", "Carregar Packette", "加载 Packette"),
            ["pointer_broadcast"] = ("Emisión", "Transmissão", "节目播放"),
            ["pointer_return"] = ("Volver a la pantalla anterior", "Voltar à tela anterior", "返回上一个界面"),
            ["pointer_next_chapter"] = ("Capítulo siguiente", "Próximo capítulo", "下一章"),
            ["pointer_previous_chapter"] = ("Capítulo anterior", "Capítulo anterior", "上一章"),
            ["pointer_rewind"] = ("Retroceder", "Retroceder", "快退"),
            ["pointer_fast_forward"] = ("Avanzar rápido", "Avançar rapidamente", "快进"),
            ["message_subject"] = ("Asunto: {0}", "Assunto: {0}", "主题：{0}"),
            ["message_unread"] = ("{0}, sin leer", "{0}, não lida", "{0}，未读"),
            ["message_page_position"] = ("Página {0} de {1}", "Página {0} de {1}", "第 {0} 页，共 {1} 页"),
            ["message_inbox_summary"] = ("Bandeja de entrada: {0} en total, {1} sin leer", "Caixa de entrada: {0} no total, {1} não lidas", "收件箱：共 {0} 封，{1} 封未读"),
            ["message_inbox_summary_page"] = ("Bandeja de entrada: {0} en total, {1} sin leer. {2}", "Caixa de entrada: {0} no total, {1} não lidas. {2}", "收件箱：共 {0} 封，{1} 封未读。{2}"),
        };

        internal static string Get(Language language, string key)
        {
            if (!ByKey.TryGetValue(key, out var text)) return null;
            return language switch
            {
                Language.EUROPEAN_SPANISH => text.Es,
                Language.BRAZILIAN_PORTUGUESE => text.PtBr,
                Language.CHINESE_SIMPLIFIED => text.ZhHans,
                _ => null
            };
        }
    }
}
