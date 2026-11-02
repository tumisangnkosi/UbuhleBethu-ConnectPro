package com.example.ubuhlebethumapp.ui

import android.view.LayoutInflater
import android.view.View
import android.view.ViewGroup
import android.widget.TextView
import androidx.recyclerview.widget.RecyclerView
import com.example.ubuhlebethumapp.R
import com.example.ubuhlebethumapp.network.ConversationMessage

/**
 * RecyclerView adapter that renders AI chat bubbles.
 * User messages appear right-aligned (red bubble); assistant messages left-aligned (grey bubble).
 */
class AiChatAdapter(
    private val messages: MutableList<ConversationMessage> = mutableListOf()
) : RecyclerView.Adapter<AiChatAdapter.ChatViewHolder>() {

    inner class ChatViewHolder(itemView: View) : RecyclerView.ViewHolder(itemView) {
        val tvUser: TextView = itemView.findViewById(R.id.tvUserMessage)
        val tvAssistant: TextView = itemView.findViewById(R.id.tvAssistantMessage)
    }

    override fun onCreateViewHolder(parent: ViewGroup, viewType: Int): ChatViewHolder {
        val view = LayoutInflater.from(parent.context)
            .inflate(R.layout.item_ai_chat_message, parent, false)
        return ChatViewHolder(view)
    }

    override fun onBindViewHolder(holder: ChatViewHolder, position: Int) {
        val msg = messages[position]
        when (msg.role) {
            "user" -> {
                holder.tvUser.visibility = View.VISIBLE
                holder.tvAssistant.visibility = View.GONE
                holder.tvUser.text = msg.content
            }
            else -> {
                holder.tvAssistant.visibility = View.VISIBLE
                holder.tvUser.visibility = View.GONE
                holder.tvAssistant.text = msg.content
            }
        }
    }

    override fun getItemCount(): Int = messages.size

    /** Append a new message and scroll notification. */
    fun addMessage(msg: ConversationMessage) {
        messages.add(msg)
        notifyItemInserted(messages.size - 1)
    }
}
