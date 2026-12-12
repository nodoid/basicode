package com.basicode4.rider;

import com.intellij.openapi.vfs.VirtualFile;
import com.intellij.ui.ColoredTextContainer;
import com.intellij.xdebugger.XSourcePosition;
import com.intellij.xdebugger.frame.XCompositeNode;
import com.intellij.xdebugger.frame.XNamedValue;
import com.intellij.xdebugger.frame.XStackFrame;
import com.intellij.xdebugger.frame.XValueChildrenList;
import com.intellij.xdebugger.impl.XSourcePositionImpl;
import org.jetbrains.annotations.NotNull;
import org.jetbrains.annotations.Nullable;

import java.util.List;

/** One DAP stack frame: a BASIC line number mapped back to its physical editor line. */
final class BasiCode4StackFrame extends XStackFrame {
    private final VirtualFile file;
    private final int physicalLine;
    private final String displayName;
    private final List<XNamedValue> values;

    BasiCode4StackFrame(VirtualFile file, int physicalLine, String displayName, List<XNamedValue> values) {
        this.file = file;
        this.physicalLine = physicalLine;
        this.displayName = displayName;
        this.values = values;
    }

    @Override
    public @Nullable XSourcePosition getSourcePosition() {
        return physicalLine > 0 ? XSourcePositionImpl.create(file, physicalLine - 1) : null;
    }

    @Override
    public void customizePresentation(@NotNull ColoredTextContainer node) {
        node.append(displayName, com.intellij.ui.SimpleTextAttributes.REGULAR_ATTRIBUTES);
    }

    @Override
    public void computeChildren(@NotNull XCompositeNode node) {
        XValueChildrenList list = new XValueChildrenList();
        for (XNamedValue value : values) {
            list.add(value);
        }

        node.addChildren(list, true);
    }
}
